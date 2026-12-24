using System.Runtime.CompilerServices;
using System.Text.Json;
using CineGloss.Core.Abstractions;
using CineGloss.Core.SeriesContext;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Core.Translation.Tracing;
using Xunit;

namespace CineGloss.Core.Tests.Translation;

public sealed class TranslationNetworkWaitTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    private static IReadOnlyList<Cue> MakeCues(int count) =>
        Enumerable.Range(0, count)
            .Select(i => new Cue(i, TimeSpan.FromSeconds(i * 2), TimeSpan.FromSeconds(i * 2 + 1), $"Line {i} hello world.", null))
            .ToArray();

    private static int[] ItemIds(ChatRequest request)
    {
        using var doc = JsonDocument.Parse(request.UserContent);
        return doc.RootElement.GetProperty("items").EnumerateArray().Select(e => e.GetProperty("id").GetInt32()).ToArray();
    }

    private static IEnumerable<ChatStreamUpdate> AnswerAll(ChatRequest request)
    {
        var ids = ItemIds(request);
        var itemsJson = string.Join(',', ids.Select(id => $"{{\"id\":{id},\"translation\":\"译文{id}\",\"glosses\":[]}}"));
        return
        [
            new ChatStreamUpdate.Content($"{{\"items\":[{itemsJson}]}}"),
            new ChatStreamUpdate.Completed(ChatFinish.Stop, "stop", null)
        ];
    }

    private static async Task<JobSnapshot> WaitForStateAsync(TranslationQueue queue, string mediaId, Func<JobSnapshot?, bool> predicate, int timeoutMs = 5000)
    {
        var key = new TranslationJobKey(mediaId, "t1");
        var tcs = new TaskCompletionSource<JobSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Handler(object? _, TranslationChanged e)
        {
            if (e.MediaId != mediaId)
                return;
            var snap = queue.Snapshot(key);
            if (predicate(snap))
                tcs.TrySetResult(snap!);
        }

        queue.Changed += Handler;
        try
        {
            var initial = queue.Snapshot(key);
            if (predicate(initial))
                return initial!;
            using var cts = new CancellationTokenSource(timeoutMs);
            return await tcs.Task.WaitAsync(cts.Token);
        }
        finally
        {
            queue.Changed -= Handler;
        }
    }

    private static (TranslationQueue Queue, FakeChatTransport Transport, MemoryTranslationStore Store, TestSettings Settings, FakeNetworkStatus Network, ControlledDelay Delay, MemoryRequestTraceStore Traces, MemoryLog Log) Create(
        NetworkConnection initialNetwork = NetworkConnection.Other,
        string baseUrl = "https://api.deepseek.com",
        int firstBatchSize = 10,
        int batchSize = 10,
        bool wifiOnly = false,
        ISeriesContextStore? contexts = null)
    {
        var transport = new FakeChatTransport();
        var store = new MemoryTranslationStore();
        var settings = new TestSettings(new AppSettings
        {
            Translation = new TranslationSettings
            {
                Provider = baseUrl.StartsWith("https://api.deepseek.com", StringComparison.Ordinal) ? ChatProvider.DeepSeek : ChatProvider.OpenAiCompatible,
                BaseUrl = baseUrl,
                FirstBatchSize = firstBatchSize,
                BatchSize = batchSize,
                WifiOnly = wifiOnly
            }
        });
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        var network = new FakeNetworkStatus(initialNetwork);
        var delay = new ControlledDelay();
        var clock = new FixedClock(T0);
        var log = new MemoryLog();
        var traces = new MemoryRequestTraceStore();
        var preparer = contexts is null ? null : new SeriesContextPreparer(transport, new UnusedSearch(), contexts, settings, delay, clock, log, traces);
        var queue = new TranslationQueue(transport, store, () => null, settings, secrets, delay, clock, log, () => 0.5, preparer, contexts, traces, network);
        return (queue, transport, store, settings, network, delay, traces, log);
    }

    [Fact]
    public async Task Starting_offline_waits_without_sending()
    {
        var (queue, transport, _, _, network, _, _, _) = Create(initialNetwork: NetworkConnection.None);
        using (queue)
        {
            transport.Fallback = AnswerAll;
            queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(5), "h1", 0, false));

            var waiting = await WaitForStateAsync(queue, "m1", s => s?.Wait == TranslationWait.Network);
            Assert.Equal(TranslationWait.Network, waiting.Wait);
            Assert.Single(queue.ActiveJobs);
            Assert.Empty(transport.Requests);

            network.Set(NetworkConnection.Other);
            var done = await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);
            Assert.Equal(TranslationWait.None, done.Wait);
            Assert.Equal(5, done.DoneCues);
        }
    }

    [Fact]
    public async Task Offline_during_receive_returns_batches_to_waiting()
    {
        var store = new MemoryTranslationStore();
        var settings = new TestSettings(new AppSettings
        {
            Translation = new TranslationSettings { FirstBatchSize = 2, BatchSize = 2 }
        });
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        var network = new FakeNetworkStatus(NetworkConnection.Other);
        var traces = new MemoryRequestTraceStore();
        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requested = new List<int[]>();
        var firstAttempt = true;
        var streamStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var transport = new CallbackTransport(async (req, ct) =>
        {
            var ids = ItemIds(req);
            lock (requested)
                requested.Add(ids);
            if (firstAttempt)
            {
                firstAttempt = false;
                streamStarted.TrySetResult();
                await hold.Task.WaitAsync(ct);
            }
            return AnswerAll(req);
        });

        using var queue = new TranslationQueue(transport, store, () => null, settings, secrets, new ControlledDelay(), new FixedClock(T0), new MemoryLog(), () => 0.5, traces: traces, network: network);
        var cues = MakeCues(2);
        queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", cues, "h1", 0, false));
        await streamStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // Save cue 0 before dropping network to verify accepted cues aren't re-requested.
        var rev = store.Find(queue.CurrentCacheKey("h1", "")!, RevisionState.Building)!;
        store.SaveResults(rev.Id, [new CueResult(0, "已译0", [])]);

        network.Set(NetworkConnection.None);
        var waiting = await WaitForStateAsync(queue, "m1", s => s?.Wait == TranslationWait.Network);
        Assert.Equal(JobState.Running, waiting.State);
        Assert.All(waiting.Rows, row => Assert.Equal(BatchState.Waiting, row.State));
        Assert.Contains(traces.Saved, s => s.Record.Result.Outcome == TraceOutcome.Cancelled);

        network.Set(NetworkConnection.Other);
        var done = await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);
        var batch = Assert.Single(done.Rows);
        Assert.Equal(1, batch.Attempt);
        Assert.Empty(batch.Failures);
    }

    [Fact]
    public async Task Offline_during_backoff_does_not_count()
    {
        var (queue, transport, _, _, network, delay, _, _) = Create();
        using (queue)
        {
            delay.Hold();
            var backoffEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            delay.OnDelay = (_, _) => backoffEntered.TrySetResult();

            transport.EnqueueError(ChatErrorKind.Network);
            queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "h1", 0, false));
            await backoffEntered.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

            // Drop network during backoff; this failure must not count.
            network.Set(NetworkConnection.None);
            await WaitForStateAsync(queue, "m1", s => s?.Wait == TranslationWait.Network);

            // After resuming, allow 3 more failures; a 4th retry (total 5 requests) must still be sent.
            delay.ReleaseAll();
            delay.OnDelay = null;
            transport.EnqueueError(ChatErrorKind.Network);
            transport.EnqueueError(ChatErrorKind.Network);
            transport.EnqueueError(ChatErrorKind.Network);
            transport.Enqueue(AnswerAll);

            network.Set(NetworkConnection.Other);
            var done = await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);
            Assert.Equal(5, transport.Requests.Count);
            Assert.Equal(JobState.Completed, done.State);
        }
    }

    [Fact]
    public async Task Failure_after_sequence_change_does_not_count()
    {
        var store = new MemoryTranslationStore();
        var settings = new TestSettings(new AppSettings { Translation = new TranslationSettings { FirstBatchSize = 2, BatchSize = 2 } });
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        var network = new FakeNetworkStatus(NetworkConnection.Other);
        var attempt = 0;
        var transport = new CallbackTransport(async (req, ct) =>
        {
            if (Interlocked.Increment(ref attempt) == 1)
            {
                await Task.Yield();
                network.Set(NetworkConnection.None);
                network.Set(NetworkConnection.Other);
                throw new ChatTransportException(ChatErrorKind.Network, statusCode: null, retryAfter: null);
            }
            return AnswerAll(req);
        });

        using var queue = new TranslationQueue(transport, store, () => null, settings, secrets, new ControlledDelay(), new FixedClock(T0), new MemoryLog(), () => 0.5, network: network);
        queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "h1", 0, false));
        var done = await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);

        Assert.Equal(2, attempt);
        var row = Assert.Single(done.Rows);
        Assert.Empty(row.Failures);
    }

    [Fact]
    public async Task Offline_while_preparing_context_restarts_preparation()
    {
        var contexts = new MemoryContexts();
        var store = new MemoryTranslationStore();
        var settings = new TestSettings(new AppSettings { Translation = new TranslationSettings { FirstBatchSize = 2, BatchSize = 2 } });
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        var network = new FakeNetworkStatus(NetworkConnection.Other);
        var delay = new ControlledDelay();
        var clock = new FixedClock(T0);
        var log = new MemoryLog();
        var contextStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var contextCalls = 0;
        var transport = new CallbackTransport(async (req, ct) =>
        {
            if (!req.UserContent.Contains("\"items\"", StringComparison.Ordinal))
            {
                if (Interlocked.Increment(ref contextCalls) == 1)
                {
                    contextStarted.TrySetResult();
                    await Task.Delay(Timeout.Infinite, ct);
                }
                return
                [
                    new ChatStreamUpdate.Content("""{"background":"背景","glossary":[{"source":"Sample","target":"样例"}]}"""),
                    new ChatStreamUpdate.Completed(ChatFinish.Stop, "stop", null)
                ];
            }
            return AnswerAll(req);
        });

        var preparer = new SeriesContextPreparer(transport, new UnusedSearch(), contexts, settings, delay, clock, log);
        using var queue = new TranslationQueue(transport, store, () => null, settings, secrets, delay, clock, log, () => 0.5, preparer, contexts, network: network);
        queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "h1", 0, false)
        {
            Series = new SeriesRequest("tv:sample", "Sample", null, 1)
        });

        await contextStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        network.Set(NetworkConnection.None);
        await WaitForStateAsync(queue, "m1", s => s?.Wait == TranslationWait.Network);

        network.Set(NetworkConnection.Other);
        var done = await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);
        Assert.Equal(ContextState.Ready, done.Context);
        Assert.NotNull(done.ContextRecord);
        Assert.Single(done.ContextRecord!.Glossary);
        Assert.Equal(2, contextCalls);
    }

    [Fact]
    public async Task Series_context_failure_before_offline_report_is_redone()
    {
        var contexts = new MemoryContexts();
        var store = new MemoryTranslationStore();
        var settings = new TestSettings(new AppSettings { Translation = new TranslationSettings { FirstBatchSize = 2, BatchSize = 2 } });
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        var network = new FakeNetworkStatus(NetworkConnection.Other);
        var delay = new ControlledDelay();
        var twoSecondWait = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        delay.OnDelay = (d, _) =>
        {
            if (d == TimeSpan.FromSeconds(2))
            {
                network.Set(NetworkConnection.None);
                twoSecondWait.TrySetResult();
            }
        };
        var clock = new FixedClock(T0);
        var log = new MemoryLog();
        var contextCalls = 0;
        var transport = new CallbackTransport(async (req, ct) =>
        {
            await Task.Yield();
            if (!req.UserContent.Contains("\"items\"", StringComparison.Ordinal))
            {
                if (Interlocked.Increment(ref contextCalls) == 1)
                    throw new ChatTransportException(ChatErrorKind.Network, statusCode: null, retryAfter: null);
                return
                [
                    new ChatStreamUpdate.Content("""{"background":"背景","glossary":[{"source":"Sample","target":"样例"}]}"""),
                    new ChatStreamUpdate.Completed(ChatFinish.Stop, "stop", null)
                ];
            }
            return AnswerAll(req);
        });

        var preparer = new SeriesContextPreparer(transport, new UnusedSearch(), contexts, settings, delay, clock, log);
        using var queue = new TranslationQueue(transport, store, () => null, settings, secrets, delay, clock, log, () => 0.5, preparer, contexts, network: network);
        queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "h1", 0, false)
        {
            Series = new SeriesRequest("tv:sample", "Sample", null, 1)
        });

        await twoSecondWait.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await WaitForStateAsync(queue, "m1", s => s?.Wait == TranslationWait.Network);

        network.Set(NetworkConnection.Other);
        var done = await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);
        Assert.Equal(ContextState.Ready, done.Context);
        Assert.NotNull(done.ContextRecord);
        Assert.Equal(2, contextCalls);
    }

    [Fact]
    public async Task Stop_while_waiting_stops_at_once()
    {
        var (queue, transport, _, _, _, _, _, _) = Create(initialNetwork: NetworkConnection.None);
        using (queue)
        {
            queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "h1", 0, false));
            await WaitForStateAsync(queue, "m1", s => s?.Wait == TranslationWait.Network);

            queue.Stop(new TranslationJobKey("m1", "t1"));
            var stopped = await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Stopped);
            Assert.Equal(TranslationWait.None, stopped.Wait);
            Assert.All(stopped.Rows, row => Assert.Equal(BatchState.Cancelled, row.State));
            Assert.Empty(transport.Requests);
        }
    }

    [Fact]
    public async Task Wifi_only_waits_on_cellular_and_resumes_when_turned_off()
    {
        var (queue, transport, _, settings, network, _, _, _) = Create(initialNetwork: NetworkConnection.Cellular, wifiOnly: true);
        using (queue)
        {
            transport.Fallback = AnswerAll;
            queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "h1", 0, false));
            var waiting = await WaitForStateAsync(queue, "m1", s => s?.Wait == TranslationWait.WiFi);
            Assert.Equal(TranslationWait.WiFi, waiting.Wait);
            Assert.Empty(transport.Requests);

            settings.Update(s => s with { Translation = s.Translation with { WifiOnly = false } });
            var done = await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);
            Assert.Equal(TranslationWait.None, done.Wait);
            Assert.Equal(2, done.DoneCues);
        }
    }

    [Fact]
    public async Task Service_unreachable_while_online_fails_after_three_retries()
    {
        var (queue, transport, _, _, _, _, _, _) = Create(initialNetwork: NetworkConnection.Other);
        using (queue)
        {
            for (var i = 0; i < 4; i++)
                transport.EnqueueError(ChatErrorKind.Network);

            var sawWait = false;
            queue.Changed += (_, _) =>
            {
                if (queue.Snapshot(new TranslationJobKey("m1", "t1"))?.Wait != TranslationWait.None)
                    sawWait = true;
            };

            queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "h1", 0, false));
            var failed = await WaitForStateAsync(queue, "m1", s => s?.State == JobState.CompletedWithFailures);

            Assert.Equal(4, transport.Requests.Count);
            Assert.False(sawWait);
            Assert.Equal(TranslationWait.None, failed.Wait);
        }
    }

    [Theory]
    [InlineData("http://localhost:8099")]
    [InlineData("http://127.0.0.1:8099")]
    [InlineData("http://[::1]:8099")]
    public async Task Loopback_address_never_waits(string baseUrl)
    {
        var (queue, transport, _, _, _, _, _, _) = Create(initialNetwork: NetworkConnection.None, baseUrl: baseUrl);
        using (queue)
        {
            transport.Fallback = AnswerAll;
            queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "h1", 0, false));
            var done = await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);
            Assert.Equal(TranslationWait.None, done.Wait);
            Assert.Equal(2, done.DoneCues);
        }
    }

    [Fact]
    public async Task Waiting_time_is_not_counted_and_resume_uses_current_position()
    {
        var (queue, transport, _, _, network, _, _, _) = Create(initialNetwork: NetworkConnection.None, firstBatchSize: 2, batchSize: 2);
        using (queue)
        {
            transport.Fallback = AnswerAll;
            queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(10), "h1", 0, false));
            var w1 = await WaitForStateAsync(queue, "m1", s => s?.Wait == TranslationWait.Network);
            var elapsedBefore = w1.Elapsed;

            await Task.Delay(120, TestContext.Current.CancellationToken);
            var w2 = queue.Snapshot(new TranslationJobKey("m1", "t1"))!;
            Assert.Equal(elapsedBefore, w2.Elapsed);

            queue.UpdatePosition(new TranslationJobKey("m1", "t1"), 8);
            network.Set(NetworkConnection.Other);
            await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);

            var firstIds = ItemIds(transport.Requests[0]);
            Assert.Contains(8, firstIds);
        }
    }

    private sealed class UnusedSearch : ISearchProvider
    {
        public Task<IReadOnlyList<SearchHit>> SearchAsync(string query, int maxResults, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<SearchHit>>([]);
    }

    private sealed class MemoryContexts : ISeriesContextStore
    {
        private readonly List<SeriesContextRecord> records = [];
        public SeriesContextRecord? LatestReady(string seriesKey) => records.LastOrDefault(r => r.SeriesKey == seriesKey && r.IsReady);
        public SeriesContextRecord? Latest(string seriesKey) => records.LastOrDefault(r => r.SeriesKey == seriesKey);
        public SeriesContextRecord? Find(string seriesKey, int revision) => records.Find(r => r.SeriesKey == seriesKey && r.Revision == revision);
        public SeriesContextRecord Save(string seriesKey, bool isReady, string background, IReadOnlyList<GlossaryEntry> glossary,
            SeriesContextSources sources, DateTimeOffset now)
        {
            var record = new SeriesContextRecord(seriesKey, (Latest(seriesKey)?.Revision ?? 0) + 1, isReady, background, glossary, sources, now);
            records.Add(record);
            return record;
        }
    }

    private sealed class TestSettings(AppSettings initial) : ISettingsStore
    {
        private AppSettings current = initial;
        public AppSettings Current => current;
        public event EventHandler? Changed;
        public void Update(Func<AppSettings, AppSettings> change)
        {
            current = change(current);
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }

    private sealed class ControlledDelay : IDelay
    {
        private readonly object gate = new();
        private TaskCompletionSource? hold;
        public Action<TimeSpan, CancellationToken>? OnDelay { get; set; }

        public void Hold()
        {
            lock (gate)
                hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public void ReleaseAll()
        {
            TaskCompletionSource? tcs;
            lock (gate)
            {
                tcs = hold;
                hold = null;
            }
            tcs?.TrySetResult();
        }

        public Task DelayAsync(TimeSpan delay, CancellationToken ct)
        {
            if (delay >= TimeSpan.FromSeconds(30))
                return Task.Delay(Timeout.Infinite, ct);
            OnDelay?.Invoke(delay, ct);
            TaskCompletionSource? tcs;
            lock (gate)
                tcs = hold;
            return tcs is null ? Task.CompletedTask : tcs.Task.WaitAsync(ct);
        }
    }

    private sealed class CallbackTransport(Func<ChatRequest, CancellationToken, Task<IEnumerable<ChatStreamUpdate>>> handler) : IChatTransport
    {
        public async IAsyncEnumerable<ChatStreamUpdate> StreamAsync(ChatRequest request, [EnumeratorCancellation] CancellationToken ct)
        {
            var updates = await handler(request, ct).ConfigureAwait(false);
            foreach (var u in updates)
            {
                ct.ThrowIfCancellationRequested();
                yield return u;
            }
        }
    }
}
