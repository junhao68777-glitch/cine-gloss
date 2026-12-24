using System.Runtime.CompilerServices;
using System.Text.Json;
using CineGloss.Core.Abstractions;
using CineGloss.Core.SeriesContext;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Core.Translation.Reference;
using CineGloss.Core.Translation.Tracing;
using Xunit;

namespace CineGloss.Core.Tests.Translation;

public sealed class TranslationQueueTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    private static IReadOnlyList<Cue> MakeCues(int count) =>
        Enumerable.Range(0, count)
            .Select(i => new Cue(i, TimeSpan.FromSeconds(i * 2), TimeSpan.FromSeconds(i * 2 + 1), $"Line {i} hello world.", null))
            .ToArray();

    private static int[] ItemIds(ChatRequest request)
    {
        using var doc = JsonDocument.Parse(request.UserContent);
        return doc.RootElement.GetProperty("items").EnumerateArray().Select(e => e.GetProperty("id").GetInt32()).ToArray();
    }

    private static IEnumerable<ChatStreamUpdate> AnswerAll(ChatRequest request, ChatUsage? usage = null)
    {
        var ids = ItemIds(request);
        var itemsJson = string.Join(',', ids.Select(id => $"{{\"id\":{id},\"translation\":\"译文{id}\",\"glosses\":[]}}"));
        return
        [
            new ChatStreamUpdate.Content($"{{\"items\":[{itemsJson}]}}"),
            new ChatStreamUpdate.Completed(ChatFinish.Stop, "stop", usage)
        ];
    }

    private static (TranslationQueue Queue, FakeChatTransport Transport, MemoryTranslationStore Store, TestSettings Settings, MemorySecretStore Secrets, MemoryLog Log) Create(
        int firstBatchSize = 10,
        int batchSize = 10,
        bool withKey = true,
        ISeriesContextStore? contexts = null,
        IRequestTraceStore? traces = null)
    {
        var transport = new FakeChatTransport();
        var store = new MemoryTranslationStore();
        var settings = new TestSettings(new AppSettings
        {
            Translation = new TranslationSettings { FirstBatchSize = firstBatchSize, BatchSize = batchSize }
        });
        var secrets = new MemorySecretStore();
        if (withKey)
            secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        var delay = new ManualDelay();
        if (contexts is not null)
            delay.HoldNext();
        var clock = new FixedClock(T0);
        var log = new MemoryLog();
        var preparer = contexts is null ? null : new SeriesContextPreparer(transport, new UnusedSearch(), contexts, settings, delay, clock, log, traces);
        var queue = new TranslationQueue(transport, store, () => null, settings, secrets, delay, clock, log, () => 0.5, preparer, contexts, traces);
        return (queue, transport, store, settings, secrets, log);
    }

    private static async Task<JobSnapshot> WaitForStateAsync(TranslationQueue queue, string mediaId, Func<JobSnapshot?, bool> predicate, int timeoutMs = 5000)
    {
        var tcs = new TaskCompletionSource<JobSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Handler(object? _, TranslationChanged e)
        {
            if (e.MediaId != mediaId) return;
            var snap = queue.Snapshot(new TranslationJobKey(mediaId, "t1"));
            if (predicate(snap))
                tcs.TrySetResult(snap!);
        }

        queue.Changed += Handler;
        try
        {
            var initial = queue.Snapshot(new TranslationJobKey(mediaId, "t1"));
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

    [Fact]
    public async Task Reference_changes_cache_key_and_display()
    {
        var (queue, transport, _, _, _, _) = Create();
        using (queue)
        {
            var request = ReferenceRequest();
            transport.Enqueue(req => AnswerAll(req));
            queue.Start(request);
            await WaitForStateAsync(queue, "m1", job => job?.State == JobState.Completed);

            var display = queue.Display(request.SourceHash, "r1");
            Assert.Equal(DisplaySource.CurrentReady, display.Source);
            Assert.Equal(new RevisionReference("r1", "简体中文 · 内封"), display.Revision?.Reference);
            Assert.Equal("r1", queue.LinkedReferenceFingerprint("m1", "t1"));
            Assert.Equal(DisplaySource.OldConfig, queue.Display(request.SourceHash, "").Source);
            Assert.Equal(VideoTranslationState.Translated, queue.StatusOf("m1", "t1").State);
        }
    }

    [Fact]
    public async Task Retranslate_without_reference_keeps_reference_cache()
    {
        var (queue, transport, _, _, _, _) = Create();
        using (queue)
        {
            var request = ReferenceRequest();
            transport.Enqueue(req => AnswerAll(req));
            queue.Start(request);
            var first = await WaitForStateAsync(queue, "m1", job => job?.State == JobState.Completed);
            transport.Enqueue(req => AnswerAll(req));
            queue.Start(request with { Reference = null, Retranslate = true });
            await WaitForStateAsync(queue, "m1", job => job?.State == JobState.Completed && job.RevisionId != first.RevisionId);

            Assert.Equal(DisplaySource.CurrentReady, queue.Display(request.SourceHash, "").Source);
            Assert.Equal(DisplaySource.CurrentReady, queue.Display(request.SourceHash, "r1").Source);
            Assert.Equal("", queue.LinkedReferenceFingerprint("m1", "t1"));
        }
    }

    private static TranslationJobRequest ReferenceRequest()
    {
        var cues = MakeCues(2);
        var reference = new PreparedReference("zh", "简体中文 · 内封",
            cues.Select(cue => new ReferenceCue(cue.Index, cue.Start, cue.End, "官方句")).ToArray(), TimeSpan.Zero, "r1")
        {
            CharsPerCue = 3,
        };
        return new TranslationJobRequest("m1", "Ep1", "t1", cues, "hash1", 0, false) { Reference = reference };
    }

    [Fact]
    public void CanSearchFor_is_false_when_fallback_key_is_ready()
    {
        var contexts = new MemoryContexts();
        contexts.Save("tv:sample", true, "旧背景", [new GlossaryEntry("Jon", "琼恩", "角色")],
            new SeriesContextSources(false, 0), T0);
        var (queue, _, _, _, _, _) = Create(contexts: contexts);
        using (queue)
        {
            var request = new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(10), "hash1", 0, false)
            {
                Series = new SeriesRequest("tmdb:tv:7", "Sample", 2015, 5) { FallbackSeriesKey = "tv:sample" }
            };
            Assert.False(queue.CanSearchFor(request));
            Assert.NotNull(queue.PreparedContext(request.Series));
        }
    }

    [Fact]
    public async Task StopAll_stops_running_and_queued_jobs_without_starting_the_next()
    {
        var (queue, transport, _, _, _, _) = Create();
        using (queue)
        {
            transport.EnqueueHang();
            var first = new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(10), "hash1", 0, false);
            var second = new TranslationJobRequest("m2", "Ep2", "t1", MakeCues(10), "hash2", 0, false);
            queue.Start(first);
            var deadline = DateTime.UtcNow.AddMilliseconds(2000);
            while (transport.Requests.Count == 0 && DateTime.UtcNow < deadline)
                await Task.Delay(5, TestContext.Current.CancellationToken);
            Assert.Single(transport.Requests);
            queue.Start(second);
            Assert.Equal(JobState.Queued, queue.Snapshot(second.Key)?.State);

            queue.StopAll();

            await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Stopped, timeoutMs: 2000);
            Assert.Equal(JobState.Stopped, queue.Snapshot(first.Key)?.State);
            Assert.Equal(JobState.Stopped, queue.Snapshot(second.Key)?.State);
            Assert.Empty(queue.ActiveJobs);
            Assert.Single(transport.Requests);
        }
    }

    [Fact]
    public async Task SaveResults_exception_stops_job_and_starts_next()
    {
        var innerStore = new MemoryTranslationStore();
        var store = new ThrowingOnFirstSaveStore(innerStore);
        var transport = new FakeChatTransport { Fallback = req => AnswerAll(req) };
        var settings = new TestSettings(new AppSettings
        {
            Translation = new TranslationSettings { FirstBatchSize = 2, BatchSize = 2 }
        });
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        var log = new MemoryLog();
        using var queue = new TranslationQueue(transport, store, () => null, settings, secrets, new ManualDelay(), new FixedClock(T0), log, () => 0.5);

        var first = new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "hash1", 0, false);
        var second = new TranslationJobRequest("m2", "Ep2", "t1", MakeCues(2), "hash2", 0, false);
        queue.Start(first);
        queue.Start(second);

        var firstSnap = await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Stopped);
        var secondSnap = await WaitForStateAsync(queue, "m2", s => s?.State == JobState.Completed);

        Assert.Equal(JobState.Stopped, firstSnap.State);
        Assert.Equal(JobState.Completed, secondSnap.State);
        Assert.Empty(queue.ActiveJobs);
        Assert.Contains(log.Entries, e => e.EventName == "translation.worker" && e.Fields.Contains("InvalidOperationException"));
    }

    private sealed class ThrowingOnFirstSaveStore(ITranslationStore inner) : ITranslationStore
    {
        private int threw;
        public TranslationRevision? Find(string cacheKey, RevisionState state) => inner.Find(cacheKey, state);
        public TranslationRevision? LatestReadyForSource(string sourceHash, string excludeCacheKey) => inner.LatestReadyForSource(sourceHash, excludeCacheKey);
        public TranslationRevision CreateBuilding(string sourceHash, string fingerprint, string cacheKey, GlossaryLock? glossary, int cueCount, DateTimeOffset now, RevisionReference? reference) =>
            inner.CreateBuilding(sourceHash, fingerprint, cacheKey, glossary, cueCount, now, reference);
        public void SaveResults(long revisionId, IReadOnlyList<CueResult> results)
        {
            if (Interlocked.Exchange(ref threw, 1) == 0)
                throw new InvalidOperationException("Simulated storage failure");
            inner.SaveResults(revisionId, results);
        }
        public IReadOnlyDictionary<int, CueResult> LoadResults(long revisionId) => inner.LoadResults(revisionId);
        public int CountResults(long revisionId) => inner.CountResults(revisionId);
        public void Promote(long revisionId) => inner.Promote(revisionId);
        public void LinkMedia(TrackLink link) => inner.LinkMedia(link);
        public IReadOnlyList<TrackLink> LinkedTracks(string mediaId) => inner.LinkedTracks(mediaId);
    }

    [Fact]
    public async Task StopAndWait_returns_after_running_job_stops()
    {
        var (queue, transport, _, _, _, _) = Create();
        using (queue)
        {
            Assert.True(await queue.StopAndWaitAsync(new TranslationJobKey("none", "t1"), TimeSpan.FromSeconds(1), CancellationToken.None));

            transport.EnqueueHang();
            queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(10), "hash1", 0, false));
            await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Running, timeoutMs: 2000);

            var stopped = await queue.StopAndWaitAsync(new TranslationJobKey("m1", "t1"), TimeSpan.FromSeconds(10), CancellationToken.None);
            Assert.True(stopped);
            Assert.Equal(JobState.Stopped, queue.Snapshot(new TranslationJobKey("m1", "t1"))?.State);
        }
    }

    [Fact]
    public async Task Forget_removes_inactive_job_snapshot()
    {
        var (queue, transport, _, _, _, _) = Create();
        using (queue)
        {
            transport.EnqueueHang();
            queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(10), "hash1", 0, false));
            await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Running, timeoutMs: 2000);

            queue.Forget(new TranslationJobKey("m1", "t1"));
            Assert.NotNull(queue.Snapshot(new TranslationJobKey("m1", "t1")));

            Assert.True(await queue.StopAndWaitAsync(new TranslationJobKey("m1", "t1"), TimeSpan.FromSeconds(10), CancellationToken.None));

            var removedCount = 0;
            queue.Changed += (_, e) =>
            {
                if (e.MediaId == "m1" && e.Kind == TranslationChangeKind.JobRemoved)
                    removedCount++;
            };
            queue.Forget(new TranslationJobKey("m1", "t1"));
            Assert.Null(queue.Snapshot(new TranslationJobKey("m1", "t1")));
            Assert.Equal(1, removedCount);
        }
    }

    [Fact]
    public async Task First_batch_is_requesting_within_one_second()
    {
        var (queue, transport, _, _, _, _) = Create();
        using (queue)
        {
            transport.EnqueueHang();
            queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(10), "hash1", 0, false));
            var snap = await WaitForStateAsync(queue, "m1",
                s => s is not null && s.Rows.Any(r => r.State == BatchState.Requesting), timeoutMs: 1000);
            Assert.Equal(JobState.Running, snap.State);
            Assert.Contains(snap.Rows, r => r.State == BatchState.Requesting);
        }
    }

    [Fact]
    public async Task Two_batches_in_flight_per_video()
    {
        var gated = new GatedTransport();
        var store = new MemoryTranslationStore();
        var settings = new TestSettings(new AppSettings { Translation = new TranslationSettings { FirstBatchSize = 10, BatchSize = 10 } });
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        using var queue = new TranslationQueue(gated, store, () => null, settings, secrets, new ManualDelay(), new FixedClock(T0), new MemoryLog(), () => 0.5);

        queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(30), "hash1", 0, false));
        await gated.WaitForInFlightCountAsync(2);
        Assert.Equal(2, gated.MaxConcurrent);

        gated.ReleaseAll();
        var snap = await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);
        Assert.Equal(2, gated.MaxConcurrent);
        Assert.Equal(30, snap.DoneCues);
    }

    [Fact]
    public async Task Second_video_waits_for_first()
    {
        var gated = new GatedTransport();
        var store = new MemoryTranslationStore();
        var settings = new TestSettings(new AppSettings { Translation = new TranslationSettings { FirstBatchSize = 10, BatchSize = 10 } });
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        using var queue = new TranslationQueue(gated, store, () => null, settings, secrets, new ManualDelay(), new FixedClock(T0), new MemoryLog(), () => 0.5);

        queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(10), "hash1", 0, false));
        queue.Start(new TranslationJobRequest("m2", "Ep2", "t1", MakeCues(10), "hash2", 0, false));

        await gated.WaitForInFlightCountAsync(1);
        Assert.Equal(JobState.Queued, queue.Snapshot(new TranslationJobKey("m2", "t1"))?.State);
        Assert.Equal(2, queue.ActiveJobs.Count);

        gated.ReleaseAll();
        await WaitForStateAsync(queue, "m2", s => s?.State == JobState.Completed);
        Assert.Empty(queue.ActiveJobs);
    }

    [Fact]
    public async Task Second_track_of_same_media_queues_behind()
    {
        var (queue, transport, _, _, _, _) = Create();
        using var ownedQueue = queue;
        transport.EnqueueHang();
        var first = new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(10), "hash1", 0, false);
        var second = first with { TrackId = "mkv:5", SourceHash = "hash2" };
        queue.Start(first);
        await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Running);
        queue.Start(second);
        queue.Start(first);

        Assert.Equal(JobState.Queued, queue.Snapshot(second.Key)?.State);
        Assert.Equal(1, queue.AheadOf(second.Key));
        Assert.True(queue.TrackStatus(second.Key, second.SourceHash, null).IsQueued);
        Assert.Equal(2, queue.ActiveJobs.Count);
    }

    [Fact]
    public async Task Status_prefers_active_then_choice_then_latest()
    {
        var (queue, transport, store, _, _, _) = Create();
        using var ownedQueue = queue;
        var first = store.CreateBuilding("hash1", "fp", "old-1", null, 3, T0, null);
        var second = store.CreateBuilding("hash2", "fp", "old-2", null, 5, T0, null);
        store.Promote(first.Id);
        store.Promote(second.Id);
        store.LinkMedia(new("m1", "t1", "English", "hash1", T0));
        store.LinkMedia(new("m1", "mkv:5", "SDH", "hash2", T0.AddSeconds(1)));

        Assert.Equal(5, queue.StatusOf("m1", null).Total);
        Assert.Equal(3, queue.StatusOf("m1", "t1").Total);
        Assert.Equal(5, queue.StatusOf("m1", "file:x.srt").Total);

        transport.EnqueueHang();
        queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(10), "hash1", 0, false));
        await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Running);
        Assert.True(queue.StatusOf("m1", "mkv:5").IsActive);
    }

    [Fact]
    public async Task Seek_reorders_pending_batches_only()
    {
        var gated = new GatedTransport();
        var store = new MemoryTranslationStore();
        var settings = new TestSettings(new AppSettings { Translation = new TranslationSettings { FirstBatchSize = 10, BatchSize = 10 } });
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        using var queue = new TranslationQueue(gated, store, () => null, settings, secrets, new ManualDelay(), new FixedClock(T0), new MemoryLog(), () => 0.5);

        queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(40), "hash1", 0, false));
        await gated.WaitForInFlightCountAsync(2);

        queue.UpdatePosition(new TranslationJobKey("m1", "t1"), 35);
        gated.ReleaseOne();
        await gated.WaitForTotalStartedAsync(3);

        var thirdIds = ItemIds(gated.Requests[2]);
        Assert.Contains(35, thirdIds);

        gated.ReleaseAll();
        await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);
    }

    [Fact]
    public async Task Stop_keeps_results_and_continue_requests_only_missing()
    {
        var gated = new GatedTransport();
        var store = new MemoryTranslationStore();
        var settings = new TestSettings(new AppSettings { Translation = new TranslationSettings { FirstBatchSize = 10, BatchSize = 10 } });
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        using var queue = new TranslationQueue(gated, store, () => null, settings, secrets, new ManualDelay(), new FixedClock(T0), new MemoryLog(), () => 0.5);

        var cues = MakeCues(30);
        queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", cues, "hash1", 0, false));
        await gated.WaitForInFlightCountAsync(2);

        // Let batch 1 finish and wait until its results are stored, then stop.
        gated.ReleaseOne();
        await WaitForStateAsync(queue, "m1", s => s is not null && s.DoneCues >= 10);
        queue.Stop(new TranslationJobKey("m1", "t1"));
        await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Stopped);

        var doneBeforeContinue = queue.Display("hash1", "").Results.Keys.ToHashSet();
        Assert.True(doneBeforeContinue.Count >= 10);
        var requestsBeforeContinue = gated.Requests.Count;

        gated.AutoRelease = true;
        queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", cues, "hash1", 0, false));
        await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);

        var requestedAfter = gated.Requests.Skip(requestsBeforeContinue).SelectMany(ItemIds).ToList();
        Assert.DoesNotContain(requestedAfter, id => doneBeforeContinue.Contains(id));
        Assert.Equal(30, queue.Display("hash1", "").Results.Count);
    }

    [Fact]
    public async Task Ready_cache_sends_nothing()
    {
        var (queue, transport, _, _, _, _) = Create();
        using (queue)
        {
            transport.Fallback = req => AnswerAll(req);
            var cues = MakeCues(10);
            queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", cues, "hash1", 0, false));
            await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);
            var countAfterFirst = transport.Requests.Count;

            queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", cues, "hash1", 0, false));
            await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);
            Assert.Equal(countAfterFirst, transport.Requests.Count);
        }
    }

    [Fact]
    public async Task Passthrough_cues_are_saved_without_requests()
    {
        var (queue, transport, _, _, _, _) = Create();
        using (queue)
        {
            var cues = new Cue[]
            {
                new(0, TimeSpan.Zero, TimeSpan.FromSeconds(1), "♪ ♪", null),
                new(1, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), "1984", null)
            };
            queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", cues, "hash-pt", 0, false));
            await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);

            Assert.Empty(transport.Requests);
            var display = queue.Display("hash-pt", "");
            Assert.Equal(DisplaySource.CurrentReady, display.Source);
            Assert.Equal("♪ ♪", display.Results[0].Translation);
            Assert.Equal("1984", display.Results[1].Translation);
        }
    }

    [Fact]
    public async Task Retranslate_keeps_previous_until_complete()
    {
        var gated = new GatedTransport { AutoRelease = true };
        var store = new MemoryTranslationStore();
        var settings = new TestSettings(new AppSettings { Translation = new TranslationSettings { FirstBatchSize = 10, BatchSize = 10 } });
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        using var queue = new TranslationQueue(gated, store, () => null, settings, secrets, new ManualDelay(), new FixedClock(T0), new MemoryLog(), () => 0.5);

        var cues = MakeCues(10);
        queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", cues, "hash1", 0, false));
        await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);
        var firstRevId = queue.Display("hash1", "").Revision!.Id;

        gated.AutoRelease = false;
        queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", cues, "hash1", 0, Retranslate: true));
        await gated.WaitForInFlightCountAsync(1);

        Assert.Equal(firstRevId, queue.Display("hash1", "").Revision!.Id);

        gated.ReleaseAll();
        await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);
        Assert.NotEqual(firstRevId, queue.Display("hash1", "").Revision!.Id);
    }

    [Fact]
    public async Task Retranslate_failure_keeps_previous_ready()
    {
        var (queue, transport, _, _, _, _) = Create();
        using (queue)
        {
            transport.Fallback = req => AnswerAll(req);
            var cues = MakeCues(10);
            queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", cues, "hash1", 0, false));
            await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);
            var firstRevId = queue.Display("hash1", "").Revision!.Id;

            transport.Fallback = null;
            transport.EnqueueError(ChatErrorKind.BadRequest, 400);
            queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", cues, "hash1", 0, Retranslate: true));
            await WaitForStateAsync(queue, "m1", s => s?.State == JobState.CompletedWithFailures);

            Assert.Equal(firstRevId, queue.Display("hash1", "").Revision!.Id);
        }
    }

    [Fact]
    public async Task Config_error_stops_job()
    {
        var (queue, transport, _, _, _, _) = Create();
        using (queue)
        {
            transport.EnqueueError(ChatErrorKind.Unauthorized, 401);
            transport.EnqueueHang();

            queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(40), "hash1", 0, false));
            var snap = await WaitForStateAsync(queue, "m1", s => s?.State == JobState.ConfigurationError);

            Assert.Equal(ChatErrorKind.Unauthorized, snap.ConfigurationError);
            Assert.Equal(401, snap.ConfigurationStatus);
            Assert.True(transport.Requests.Count <= 2);
        }
    }

    [Fact]
    public async Task Retry_failed_batches_resets_attempts()
    {
        var (queue, transport, _, _, _, _) = Create();
        using (queue)
        {
            transport.EnqueueError(ChatErrorKind.BadRequest, 400);
            queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(10), "hash1", 0, false));
            var failed = await WaitForStateAsync(queue, "m1", s => s?.State == JobState.CompletedWithFailures);
            Assert.Contains(failed.Rows, r => r.State == BatchState.Failed);

            transport.Fallback = req => AnswerAll(req);
            queue.RetryFailed(new TranslationJobKey("m1", "t1"));
            var done = await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);
            Assert.Equal(10, done.DoneCues);
        }
    }

    [Fact]
    public async Task Dispose_cancels_in_flight()
    {
        var (queue, transport, _, _, _, _) = Create();
        transport.EnqueueHang();
        queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(10), "hash1", 0, false));
        await WaitForStateAsync(queue, "m1", s => s is not null && s.Rows.Any(r => r.State == BatchState.Requesting));

        queue.Dispose();

        Assert.Throws<ObjectDisposedException>(() =>
            queue.Start(new TranslationJobRequest("m2", "Ep2", "t1", MakeCues(10), "hash2", 0, false)));
    }

    [Fact]
    public async Task Results_event_follows_store_write()
    {
        var (queue, transport, _, _, _, _) = Create();
        using (queue)
        {
            transport.Fallback = req => AnswerAll(req);
            var verified = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            queue.Changed += (_, e) =>
            {
                if (e.Kind == TranslationChangeKind.Results && e.CueIndices is { Count: > 0 })
                {
                    var display = queue.Display("hash1", "");
                    var allPresent = e.CueIndices.All(id => display.Results.ContainsKey(id));
                    verified.TrySetResult(allPresent);
                }
            };

            queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(10), "hash1", 0, false));
            Assert.True(await verified.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        }
    }

    [Fact]
    public async Task Snapshot_counts_tokens_and_progress()
    {
        var (queue, transport, _, _, _, _) = Create();
        using (queue)
        {
            transport.Fallback = req => AnswerAll(req, new ChatUsage(100, 40, 10, 50, 50));
            queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(20), "hash1", 0, false));
            var snap = await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);

            Assert.Equal(20, snap.DoneCues);
            Assert.Equal(20, snap.TotalCues);
            Assert.Equal(200, snap.InputTokens);
            Assert.Equal(80, snap.OutputTokens);
            Assert.Equal(20, snap.ReasoningTokens);
        }
    }

    [Fact]
    public async Task Status_of_media()
    {
        var transport = new FakeChatTransport();
        var store = new MemoryTranslationStore();
        var settings = new TestSettings(new AppSettings());
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        using var queue = new TranslationQueue(
            transport, store, () => null, settings, secrets,
            new ManualDelay(), new FixedClock(DateTimeOffset.UnixEpoch), new MemoryLog(), () => 0.5);

        Assert.Equal(VideoTranslationState.NotTranslated, queue.StatusOf("m1", null).State);

        var cues = MakeCues(2);
        transport.EnqueueContent("""{"items":[{"id":0,"translation":"一","glosses":[]},{"id":1,"translation":"二","glosses":[]}]}""");
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        queue.Changed += (_, e) =>
        {
            if (e.MediaId == "m1" && queue.Snapshot(new TranslationJobKey("m1", "t1"))?.State == JobState.Completed)
                done.TrySetResult();
        };

        queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", cues, "hash-status", 0, false));
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var status = queue.StatusOf("m1", null);
        Assert.Equal(VideoTranslationState.Translated, status.State);
        Assert.False(status.IsActive);
        Assert.Equal(2, status.Done);
        Assert.Equal(2, status.Total);
    }

    [Fact]
    public async Task Reuses_series_context_for_second_episode_and_counts_generation_usage_once()
    {
        var (queue, transport, store, _, _, log) = Create(contexts: new MemoryContexts());
        using var ownedQueue = queue;
        var series = new SeriesRequest("tv:sample", "Sample", null, 1);
        transport.Enqueue(_ =>
        [
            new ChatStreamUpdate.Content("""{"background":"背景","glossary":[{"source":"Sample","target":"样例"}]}"""),
            new ChatStreamUpdate.Completed(ChatFinish.Stop, "stop", new ChatUsage(40, 21, 5, 6, 34))
        ]);
        transport.Enqueue(request => AnswerAll(request));
        transport.Enqueue(request => AnswerAll(request));
        queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "h1", 0, false) { Series = series });
        var first = await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);
        queue.Start(new TranslationJobRequest("m2", "Ep2", "t1", MakeCues(2), "h2", 0, false) { Series = series });
        var second = await WaitForStateAsync(queue, "m2", s => s?.State == JobState.Completed);

        Assert.Equal(ContextState.Ready, first.Context);
        Assert.Equal(first.ContextRecord, second.ContextRecord);
        Assert.Equal(40, first.InputTokens);
        Assert.Equal(0, second.InputTokens);
        Assert.Contains(log.Entries, e => e.EventName == "series.context" && e.Fields.Contains("status=reused"));
        Assert.Equal(3, transport.Requests.Count);
        using var firstBody = JsonDocument.Parse(transport.Requests[1].UserContent);
        using var secondBody = JsonDocument.Parse(transport.Requests[2].UserContent);
        Assert.Equal(firstBody.RootElement.GetProperty("glossary").GetRawText(), secondBody.RootElement.GetProperty("glossary").GetRawText());
        Assert.Equal(new GlossaryLock(series.SeriesKey, 1), store.Find(queue.CurrentCacheKey("h2", "")!, RevisionState.Ready)?.Glossary);
    }

    [Fact]
    public async Task Failed_context_keeps_null_lock_when_continuing_a_building_revision()
    {
        var (queue, transport, store, _, _, _) = Create(contexts: new MemoryContexts());
        using var ownedQueue = queue;
        var request = new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "h1", 0, false)
        {
            Series = new("tv:sample", "Sample", null, 1)
        };
        var requestSent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ct = TestContext.Current.CancellationToken;
        transport.EnqueueContent("{}");
        transport.Enqueue(req =>
        {
            requestSent.TrySetResult();
            release.Task.WaitAsync(ct).GetAwaiter().GetResult();
            return AnswerAll(req);
        });
        try
        {
            queue.Start(request);
            await requestSent.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            Assert.Equal(ContextState.FailedSkipped, queue.Snapshot(new TranslationJobKey("m1", "t1"))?.Context);
            Assert.Null(store.Find(queue.CurrentCacheKey("h1", "")!, RevisionState.Building)!.Glossary);
            queue.Stop(new TranslationJobKey("m1", "t1"));
        }
        finally
        {
            release.TrySetResult();
        }
        await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Stopped);
        transport.Enqueue(req => AnswerAll(req));
        queue.Start(request);
        var finished = await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);
        Assert.Equal(ContextState.FailedSkipped, finished.Context);
        Assert.Equal(3, transport.Requests.Count);
        Assert.Null(store.Find(queue.CurrentCacheKey("h1", "")!, RevisionState.Ready)!.Glossary);
    }

    private sealed class UnusedSearch : ISearchProvider
    {
        public Task<IReadOnlyList<SearchHit>> SearchAsync(string query, int maxResults, CancellationToken ct) =>
            throw new InvalidOperationException("Search was not enabled for the test.");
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

    private sealed class GatedTransport : IChatTransport
    {
        private readonly object gate = new();
        private readonly List<ChatRequest> requests = [];
        private readonly Queue<TaskCompletionSource> waiters = new();
        private int inFlight;
        private int maxConcurrent;
        private int totalStarted;
        private TaskCompletionSource? waitInFlight;
        private int waitInFlightTarget;
        private TaskCompletionSource? waitStarted;
        private int waitStartedTarget;

        public bool AutoRelease { get; set; }
        public int MaxConcurrent { get { lock (gate) return maxConcurrent; } }
        public IReadOnlyList<ChatRequest> Requests { get { lock (gate) return requests.ToArray(); } }

        public Task WaitForInFlightCountAsync(int count)
        {
            lock (gate)
            {
                if (inFlight >= count)
                    return Task.CompletedTask;
                waitInFlightTarget = count;
                waitInFlight = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                return waitInFlight.Task.WaitAsync(TimeSpan.FromSeconds(5));
            }
        }

        public Task WaitForTotalStartedAsync(int count)
        {
            lock (gate)
            {
                if (totalStarted >= count)
                    return Task.CompletedTask;
                waitStartedTarget = count;
                waitStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                return waitStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            }
        }

        public void ReleaseOne()
        {
            TaskCompletionSource? tcs = null;
            lock (gate)
            {
                if (waiters.Count > 0)
                    tcs = waiters.Dequeue();
            }
            tcs?.TrySetResult();
        }

        public void ReleaseAll()
        {
            List<TaskCompletionSource> all;
            lock (gate)
            {
                AutoRelease = true;
                all = waiters.ToList();
                waiters.Clear();
            }
            foreach (var tcs in all)
                tcs.TrySetResult();
        }

        public async IAsyncEnumerable<ChatStreamUpdate> StreamAsync(ChatRequest request, [EnumeratorCancellation] CancellationToken ct)
        {
            TaskCompletionSource? tcs = null;
            lock (gate)
            {
                requests.Add(request);
                totalStarted++;
                inFlight++;
                if (inFlight > maxConcurrent)
                    maxConcurrent = inFlight;
                if (waitInFlight is not null && inFlight >= waitInFlightTarget)
                {
                    waitInFlight.TrySetResult();
                    waitInFlight = null;
                }
                if (waitStarted is not null && totalStarted >= waitStartedTarget)
                {
                    waitStarted.TrySetResult();
                    waitStarted = null;
                }
                if (!AutoRelease)
                {
                    tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    waiters.Enqueue(tcs);
                }
            }

            try
            {
                if (tcs is not null)
                    await tcs.Task.WaitAsync(ct);

                foreach (var update in AnswerAll(request))
                {
                    ct.ThrowIfCancellationRequested();
                    yield return update;
                }
            }
            finally
            {
                lock (gate)
                    inFlight--;
            }
        }
    }

    [Fact]
    public async Task Batch_snapshot_lists_trace_ids()
    {
        var traces = new MemoryRequestTraceStore();
        var (queue, transport, store, _, _, _) = Create(firstBatchSize: 5, batchSize: 5, traces: traces);
        using (queue)
        {
            transport.Fallback = req => AnswerAll(req);
            queue.Start(new TranslationJobRequest("m1", "Show", "t1", MakeCues(10), "h1", 0, Retranslate: false));

            var done = await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);
            Assert.All(done.Rows.Where(r => r.Kind == Core.Translation.Batching.TranslationRowKind.Batch), r => Assert.NotEmpty(r.TraceIds));
            var ready = store.Find(queue.CurrentCacheKey("h1", "")!, RevisionState.Ready);
            Assert.NotNull(ready);
            Assert.Equal(ready.Id, done.RevisionId);
            Assert.Equal([ready.Id], traces.Pruned);
        }
    }

    [Fact]
    public async Task Origins_follow_plan_order()
    {
        var traces = new MemoryRequestTraceStore();
        var (queue, transport, _, _, _, _) = Create(firstBatchSize: 5, batchSize: 5, traces: traces);
        using (queue)
        {
            transport.Fallback = req => AnswerAll(req);
            queue.Start(new TranslationJobRequest("m1", "Show", "t1", MakeCues(15), "h1", StartCueIndex: 5, Retranslate: false));

            await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);
            var byFirst = traces.Saved.Select(s => s.Record).ToDictionary(r => r.FirstCue!.Value);
            Assert.Equal(BatchOrigin.Backfill, byFirst[0].Origin);
            Assert.Equal(BatchOrigin.FirstFromPosition, byFirst[5].Origin);
            Assert.Equal(BatchOrigin.Forward, byFirst[10].Origin);
        }
    }

    [Fact]
    public async Task Retry_marks_origin_and_clears_trace_ids()
    {
        var traces = new MemoryRequestTraceStore();
        var (queue, transport, _, _, _, _) = Create(firstBatchSize: 5, batchSize: 5, traces: traces);
        using (queue)
        {
            transport.EnqueueError(ChatErrorKind.BadRequest, 400);
            transport.EnqueueError(ChatErrorKind.BadRequest, 400);
            queue.Start(new TranslationJobRequest("m1", "Show", "t1", MakeCues(10), "h1", 0, Retranslate: false));

            var failed = await WaitForStateAsync(queue, "m1", s => s?.State == JobState.CompletedWithFailures);
            var firstLabel = failed.Rows[0].Label;
            Assert.NotEmpty(failed.Rows[0].TraceIds);

            transport.Fallback = req => AnswerAll(req);
            queue.RetryBatch(new TranslationJobKey("m1", "t1"), firstLabel);
            var afterSingle = await WaitForStateAsync(queue, "m1", s => s?.State == JobState.CompletedWithFailures);
            var retriedFirst = traces.Saved.Last(s => s.Record.BatchLabel == firstLabel).Record;
            Assert.Equal(BatchOrigin.UserRetry, retriedFirst.Origin);
            Assert.Single(afterSingle.Rows[0].TraceIds);

            queue.RetryFailed(new TranslationJobKey("m1", "t1"));
            await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);
            var retriedSecond = traces.Saved.Last(s => s.Record.BatchLabel == failed.Rows[1].Label).Record;
            Assert.Equal(BatchOrigin.RetryFailed, retriedSecond.Origin);
        }
    }

    [Fact]
    public async Task Split_rows_record_origin()
    {
        var traces = new MemoryRequestTraceStore();
        var (queue, transport, _, _, _, _) = Create(firstBatchSize: 6, batchSize: 6, traces: traces);
        using (queue)
        {
            var first = true;
            transport.Fallback = req =>
            {
                if (first)
                {
                    first = false;
                    return
                    [
                        new ChatStreamUpdate.Content("""{"items":[]}"""),
                        new ChatStreamUpdate.Completed(ChatFinish.Length, "length", null)
                    ];
                }
                return AnswerAll(req);
            };
            queue.Start(new TranslationJobRequest("m1", "Show", "t1", MakeCues(6), "h1", 0, Retranslate: false));

            await WaitForStateAsync(queue, "m1", s => s?.State == JobState.Completed);
            var splitRecords = traces.Saved.Select(s => s.Record).Where(r => r.Origin == BatchOrigin.SplitFrom).ToArray();
            Assert.Equal(2, splitRecords.Length);
            Assert.All(splitRecords, r => Assert.Equal("1", r.SplitFrom));
        }
    }
}
