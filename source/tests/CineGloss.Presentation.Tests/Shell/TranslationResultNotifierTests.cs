using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Shell;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Shell;

public sealed class TranslationResultNotifierTests
{
    private static TranslationQueue CreateQueue(FakeChatTransport transport)
    {
        var settings = new MemorySettings();
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        return new TranslationQueue(
            transport, new MemoryTranslationStore(), () => null, settings, secrets,
            new ManualDelay(), new FixedClock(), new RecordingLog(), () => 0.5);
    }

    private static Cue[] MakeCues(int count) =>
        Enumerable.Range(0, count).Select(i => new Cue(i, TimeSpan.FromSeconds(i * 2), TimeSpan.FromSeconds(i * 2 + 1), $"Line {i}", null)).ToArray();

    private sealed class RecordingSink : ITranslationResultSink
    {
        private readonly object gate = new();
        public List<TranslationResultNotice> Shown { get; } = [];
        public List<TranslationJobKey> Cancelled { get; } = [];

        public void Show(TranslationResultNotice notice)
        {
            lock (gate) Shown.Add(notice);
        }

        public void Cancel(TranslationJobKey key)
        {
            lock (gate) Cancelled.Add(key);
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow >= deadline)
                throw new TimeoutException("Timed out waiting for condition.");
            await Task.Delay(15, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task Completed_job_posts_one_result()
    {
        var transport = new FakeChatTransport();
        transport.EnqueueContent("""{"items":[{"id":0,"translation":"一","glosses":[]},{"id":1,"translation":"二","glosses":[]}]}""");
        using var queue = CreateQueue(transport);
        var sink = new RecordingSink();
        using var notifier = new TranslationResultNotifier(queue, sink, j => $"V:{j.MediaId}", _ => false);

        queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "h1", 0, false));
        await WaitUntilAsync(() => sink.Shown.Count == 1);

        Assert.Equal("已翻译", sink.Shown[0].Title);
        Assert.Equal("V:m1", sink.Shown[0].VideoName);
        Assert.Null(sink.Shown[0].Detail);
        Assert.Single(sink.Shown);
    }

    [Fact]
    public async Task User_stop_posts_nothing()
    {
        var transport = new FakeChatTransport();
        transport.EnqueueHang();
        using var queue = CreateQueue(transport);
        var sink = new RecordingSink();
        using var notifier = new TranslationResultNotifier(queue, sink, j => j.Title, _ => false);

        var req = new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "h1", 0, false);
        queue.Start(req);
        await WaitUntilAsync(() => queue.ActiveJobs.Count == 1);

        await queue.StopAndWaitAsync(req.Key, TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Empty(sink.Shown);
    }

    [Fact]
    public async Task Watching_the_video_posts_nothing()
    {
        var transport = new FakeChatTransport();
        transport.EnqueueContent("""{"items":[{"id":0,"translation":"一","glosses":[]},{"id":1,"translation":"二","glosses":[]}]}""");
        using var queue = CreateQueue(transport);
        var sink = new RecordingSink();
        using var notifier = new TranslationResultNotifier(queue, sink, j => j.Title, id => id == "m1");

        var req = new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "h1", 0, false);
        queue.Start(req);
        await WaitUntilAsync(() => queue.Snapshot(req.Key)?.State == JobState.Completed);

        Assert.Empty(sink.Shown);
    }

    [Fact]
    public async Task Starting_again_cancels_the_old_result()
    {
        var transport = new FakeChatTransport();
        for (var i = 0; i < 4; i++)
            transport.EnqueueError(ChatErrorKind.Network);
        transport.EnqueueHang();
        using var queue = CreateQueue(transport);
        var sink = new RecordingSink();
        using var notifier = new TranslationResultNotifier(queue, sink, j => j.Title, _ => false);

        var req = new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "h1", 0, false);
        queue.Start(req);
        await WaitUntilAsync(() => sink.Shown.Count == 1);

        queue.RetryFailed(req.Key);
        await WaitUntilAsync(() => sink.Cancelled.Contains(req.Key));
        queue.Stop(req.Key);
        await queue.StopAndWaitAsync(req.Key, TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Time_limit_posts_paused_for_each_active_job_and_survives_the_stop()
    {
        var transport = new FakeChatTransport();
        transport.EnqueueHang();
        transport.EnqueueHang();
        using var queue = CreateQueue(transport);
        var sink = new RecordingSink();
        using var notifier = new TranslationResultNotifier(queue, sink, j => $"V:{j.MediaId}", _ => false);

        var req1 = new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "h1", 0, false);
        var req2 = new TranslationJobRequest("m2", "Ep2", "t1", MakeCues(2), "h2", 0, false);
        queue.Start(req1);
        queue.Start(req2);
        await WaitUntilAsync(() => queue.ActiveJobs.Count == 2);
        var cancelledBefore = sink.Cancelled.Count;

        notifier.StopForTimeLimit();
        await queue.StopAndWaitAsync(req1.Key, TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await queue.StopAndWaitAsync(req2.Key, TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(2, sink.Shown.Count);
        Assert.All(sink.Shown, n =>
        {
            Assert.Equal("翻译已暂停", n.Title);
            Assert.Equal("系统限制了后台运行时间，点开后可以继续", n.Detail);
        });
        Assert.Equal(cancelledBefore, sink.Cancelled.Count);
    }
}
