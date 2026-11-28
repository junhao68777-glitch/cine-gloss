using System.Text.Json;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Batching;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Requests;
using CineGloss.Core.Translation.Running;
using CineGloss.Core.Translation.Validation;
using Xunit;

namespace CineGloss.Core.Tests.Translation;

public sealed class BatchRunnerTests
{
    private static readonly ModelProfile Profile = new(
        ChatProvider.DeepSeek, new Uri("https://api.deepseek.com"), "deepseek-flash", 1_000_000, 393_216, "low");

    private static readonly BatchLimits Limits = new(40, 150, 10, 1_000_000, 393_216, 4096, 92);

    private static IReadOnlyList<Cue> MakeCues(int count) =>
        Enumerable.Range(0, count)
            .Select(i => new Cue(i, TimeSpan.FromSeconds(i * 2), TimeSpan.FromSeconds(i * 2 + 1), $"Cue text {i} dragon.", null))
            .ToArray();

    private static BatchWork MakeWork(int first, int count, int totalCues = 600)
    {
        var cues = MakeCues(totalCues);
        var ids = Enumerable.Range(first, count).ToArray();
        var row = new TranslationRow("1", ids[0], ids[^1], TranslationRowKind.Batch, ids);
        var items = ids.Select(id => TranslationItems.Create(cues[id], null)).ToArray();
        return new BatchWork(row, cues, items, null, Profile, Limits, "fp-test");
    }

    private static int[] ItemIds(ChatRequest request)
    {
        using var doc = JsonDocument.Parse(request.UserContent);
        return doc.RootElement.GetProperty("items").EnumerateArray().Select(e => e.GetProperty("id").GetInt32()).ToArray();
    }

    private static IEnumerable<ChatStreamUpdate> Answer(
        ChatRequest request,
        int[]? skip = null,
        ChatFinish finish = ChatFinish.Stop,
        ChatUsage? usage = null)
    {
        var skipSet = skip is null ? new HashSet<int>() : new HashSet<int>(skip);
        var ids = ItemIds(request).Where(id => !skipSet.Contains(id)).ToArray();
        var itemsJson = string.Join(',', ids.Select(id => $"{{\"id\":{id},\"translation\":\"译文{id}\",\"glosses\":[]}}"));
        var json = $"{{\"items\":[{itemsJson}]}}";
        return
        [
            new ChatStreamUpdate.Content(json),
            new ChatStreamUpdate.Completed(finish, finish.ToString().ToLowerInvariant(), usage)
        ];
    }

    private static (BatchRunner Runner, FakeChatTransport Transport, OutputEstimator Estimator, ManualDelay Delay, MemoryLog Log, RecordingBatchObserver Observer) Create(double randomValue = 0.5)
    {
        var transport = new FakeChatTransport();
        var validator = new BatchResponseValidator(new GlossFilter(null));
        var estimator = new OutputEstimator();
        var delay = new ManualDelay();
        var log = new MemoryLog();
        var observer = new RecordingBatchObserver();
        var runner = new BatchRunner(transport, validator, estimator, delay, () => randomValue, log);
        return (runner, transport, estimator, delay, log, observer);
    }

    [Fact]
    public async Task Missing_two_ids_sends_one_repair_for_them()
    {
        var (runner, transport, _, delay, _, observer) = Create();
        transport.Enqueue(req => Answer(req, skip: [541, 560]));
        transport.Enqueue(req => Answer(req));

        var outcome = await runner.RunAsync(MakeWork(first: 521, count: 40), observer, TestContext.Current.CancellationToken);

        Assert.IsType<BatchOutcome.Succeeded>(outcome);
        Assert.Equal(38, observer.AcceptedBatches[0].Count);
        Assert.Equal([541, 560], ItemIds(transport.Requests[1]));
        Assert.Empty(delay.Waits);
    }

    [Fact]
    public async Task Truncation_publishes_nothing_and_splits()
    {
        var (runner, transport, _, _, _, observer) = Create();
        transport.Enqueue(req => Answer(req, finish: ChatFinish.Length));

        var outcome = await runner.RunAsync(MakeWork(first: 0, count: 10), observer, TestContext.Current.CancellationToken);

        var split = Assert.IsType<BatchOutcome.Split>(outcome);
        Assert.Empty(observer.AcceptedBatches);
        Assert.Equal("1a", split.A.Label);
        Assert.Equal("1b", split.B.Label);
        Assert.Equal(5, split.A.CueIds.Count);
        Assert.Equal(5, split.B.CueIds.Count);
    }

    [Fact]
    public async Task Single_cue_truncation_fails()
    {
        var (runner, transport, _, _, _, observer) = Create();
        transport.Enqueue(req => Answer(req, finish: ChatFinish.Length));

        var outcome = await runner.RunAsync(MakeWork(first: 0, count: 1), observer, TestContext.Current.CancellationToken);

        var failed = Assert.IsType<BatchOutcome.Failed>(outcome);
        Assert.False(failed.IsConfigurationError);
        Assert.Equal(BatchFailureKind.TruncatedSingle, Assert.Single(observer.Failures).Kind);
    }

    [Fact]
    public async Task Retries_whole_batch_with_backoff()
    {
        var (runner, transport, _, delay, _, observer) = Create(randomValue: 0.5);
        transport.EnqueueError(ChatErrorKind.ServerError, 503);
        transport.EnqueueError(ChatErrorKind.ServerError, 503);
        transport.EnqueueError(ChatErrorKind.ServerError, 503);
        transport.Enqueue(req => Answer(req));

        var outcome = await runner.RunAsync(MakeWork(first: 0, count: 4), observer, TestContext.Current.CancellationToken);

        Assert.IsType<BatchOutcome.Succeeded>(outcome);
        Assert.Equal([TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(8)], delay.Waits);
    }

    [Fact]
    public async Task Retry_after_is_honoured()
    {
        var (runner, transport, _, delay, _, observer) = Create();
        transport.EnqueueError(ChatErrorKind.RateLimited, 429, TimeSpan.FromSeconds(7));
        transport.Enqueue(req => Answer(req));

        var outcome = await runner.RunAsync(MakeWork(first: 0, count: 4), observer, TestContext.Current.CancellationToken);

        Assert.IsType<BatchOutcome.Succeeded>(outcome);
        Assert.Equal([TimeSpan.FromSeconds(7)], delay.Waits);
    }

    [Fact]
    public async Task Retry_after_over_60_seconds_fails()
    {
        var (runner, transport, _, delay, _, observer) = Create();
        transport.EnqueueError(ChatErrorKind.RateLimited, 429, TimeSpan.FromSeconds(120));

        var outcome = await runner.RunAsync(MakeWork(first: 0, count: 4), observer, TestContext.Current.CancellationToken);

        var failed = Assert.IsType<BatchOutcome.Failed>(outcome);
        Assert.False(failed.IsConfigurationError);
        Assert.Empty(delay.Waits);
        var failure = Assert.Single(observer.Failures);
        Assert.Equal(BatchFailureKind.RetryAfterTooLong, failure.Kind);
        Assert.Equal(120, failure.WaitSeconds);
    }

    [Fact]
    public async Task Gives_up_after_three_retries_and_keeps_accepted()
    {
        var (runner, transport, _, _, _, observer) = Create();
        transport.Enqueue(req => Answer(req, skip: [38, 39]));
        transport.Enqueue(req => Answer(req, skip: [39]));
        transport.Enqueue(req => Answer(req, skip: [39]));
        transport.Enqueue(req => Answer(req, skip: [39]));

        var outcome = await runner.RunAsync(MakeWork(first: 0, count: 40), observer, TestContext.Current.CancellationToken);

        var failed = Assert.IsType<BatchOutcome.Failed>(outcome);
        Assert.False(failed.IsConfigurationError);
        Assert.Equal(39, observer.AcceptedBatches.SelectMany(b => b).Count());
    }

    [Fact]
    public async Task Configuration_error_is_not_retried()
    {
        var (runner, transport, _, _, _, observer) = Create();
        transport.EnqueueError(ChatErrorKind.Unauthorized, 401);

        var outcome = await runner.RunAsync(MakeWork(first: 0, count: 4), observer, TestContext.Current.CancellationToken);

        var failed = Assert.IsType<BatchOutcome.Failed>(outcome);
        Assert.True(failed.IsConfigurationError);
        Assert.Single(transport.Requests);
    }

    [Fact]
    public async Task Content_filter_fails_without_retry()
    {
        var (runner, transport, _, _, _, observer) = Create();
        transport.Enqueue(req => Answer(req, finish: ChatFinish.ContentFilter));

        var outcome = await runner.RunAsync(MakeWork(first: 0, count: 4), observer, TestContext.Current.CancellationToken);

        var failed = Assert.IsType<BatchOutcome.Failed>(outcome);
        Assert.False(failed.IsConfigurationError);
        Assert.Single(transport.Requests);
        Assert.Equal(BatchFailureKind.ContentFilter, Assert.Single(observer.Failures).Kind);
    }

    [Fact]
    public async Task Blank_stop_and_unparsable_are_retried()
    {
        var (runner, transport, _, _, _, observer) = Create();
        transport.EnqueueContent("   ", ChatFinish.Stop);
        transport.EnqueueContent("not json", ChatFinish.Stop);
        transport.Enqueue(req => Answer(req));

        var outcome = await runner.RunAsync(MakeWork(first: 0, count: 4), observer, TestContext.Current.CancellationToken);

        Assert.IsType<BatchOutcome.Succeeded>(outcome);
        Assert.Equal(3, transport.Requests.Count);
    }

    [Fact]
    public async Task Cancellation_stops_immediately()
    {
        var (runner, transport, _, _, _, observer) = Create();
        transport.EnqueueHang();
        using var cts = new CancellationTokenSource(50);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => runner.RunAsync(MakeWork(first: 0, count: 4), observer, cts.Token));
        Assert.Single(transport.Requests);
    }

    [Fact]
    public async Task Reports_received_count_from_stream()
    {
        var (runner, transport, _, _, _, observer) = Create();
        transport.Enqueue(_ =>
        [
            new ChatStreamUpdate.Content("""{"items":[{"id":0,"translation":"a","glosses":[]},{"id":1,"translation":"b","glosses":[]},"""),
            new ChatStreamUpdate.Content("""{"id":2,"translation":"c","glosses":[]},{"id":3,"translation":"d","glosses":[]},"""),
            new ChatStreamUpdate.Content("""{"id":4,"translation":"e","glosses":[]}]}"""),
            new ChatStreamUpdate.Completed(ChatFinish.Stop, "stop", null)
        ]);

        var outcome = await runner.RunAsync(MakeWork(first: 0, count: 5), observer, TestContext.Current.CancellationToken);

        Assert.IsType<BatchOutcome.Succeeded>(outcome);
        Assert.Equal([2, 4, 5], observer.ReceivedCounts);
    }

    [Fact]
    public async Task Usage_is_recorded_for_estimates()
    {
        var (runner, transport, estimator, _, _, observer) = Create();
        transport.Enqueue(req => Answer(req, usage: new ChatUsage(500, 1200, 200, 100, 400)));

        var outcome = await runner.RunAsync(MakeWork(first: 0, count: 10), observer, TestContext.Current.CancellationToken);

        Assert.IsType<BatchOutcome.Succeeded>(outcome);
        Assert.Equal(120.0, estimator.PerCue("fp-test"), precision: 3);
    }

    [Fact]
    public async Task Log_lines_are_whitelisted()
    {
        var (runner, transport, _, _, log, observer) = Create();
        transport.Enqueue(req => Answer(req, skip: [1], usage: new ChatUsage(100, 50, 10, 20, 80)));
        transport.Enqueue(req => Answer(req, usage: new ChatUsage(50, 20, 5, 10, 40)));

        var outcome = await runner.RunAsync(MakeWork(first: 0, count: 3), observer, TestContext.Current.CancellationToken);

        Assert.IsType<BatchOutcome.Succeeded>(outcome);
        Assert.NotEmpty(log.Entries);
        foreach (var entry in log.Entries)
        {
            Assert.Contains(entry.EventName, new[] { "translation.request", "translation.response", "translation.failure" });
            Assert.DoesNotContain("Cue text", entry.Fields);
            Assert.DoesNotContain("译文", entry.Fields);
        }
    }

    [Fact]
    public async Task TRN04_1500_cues_with_one_truncation_complete()
    {
        var (runner, transport, _, _, _, observer) = Create();
        var cues = MakeCues(1500);
        var rows = BatchPlanner.Plan(cues, new HashSet<int>(), 0, Limits, 500)
            .Where(r => r.Kind == TranslationRowKind.Batch)
            .ToList();

        var batchCall = 0;
        transport.Fallback = req =>
        {
            batchCall++;
            if (batchCall == 3)
                return Answer(req, finish: ChatFinish.Length);
            return Answer(req);
        };

        var pending = new Queue<TranslationRow>(rows);
        while (pending.Count > 0)
        {
            var row = pending.Dequeue();
            var items = row.CueIds.Select(id => TranslationItems.Create(cues[id], null)).ToArray();
            var work = new BatchWork(row, cues, items, null, Profile, Limits, "fp-test");
            var outcome = await runner.RunAsync(work, observer, TestContext.Current.CancellationToken);
            if (outcome is BatchOutcome.Split split)
            {
                pending.Enqueue(split.A);
                pending.Enqueue(split.B);
            }
            else
            {
                Assert.IsType<BatchOutcome.Succeeded>(outcome);
            }
        }

        var acceptedIds = observer.AcceptedBatches.SelectMany(b => b).Select(r => r.CueIndex).ToList();
        Assert.Equal(1500, acceptedIds.Count);
        Assert.Equal(1500, acceptedIds.Distinct().Count());
    }
}
