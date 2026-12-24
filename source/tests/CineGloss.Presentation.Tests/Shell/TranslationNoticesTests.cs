using CineGloss.Core.Translation.Batching;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Shell;

namespace CineGloss.Presentation.Tests.Shell;

public sealed class TranslationNoticesTests
{
    private static JobSnapshot MakeJob(
        string mediaId,
        JobState state,
        int done = 0,
        int total = 100,
        TranslationWait wait = TranslationWait.None,
        IReadOnlyList<BatchSnapshot>? rows = null,
        ChatErrorKind? error = null) =>
        new(mediaId, "Title", "h", state, done, total, rows ?? [], TimeSpan.Zero, 0, 0, null, error, null, ContextState.NotNeeded)
        {
            TrackId = "t1",
            Wait = wait
        };

    [Fact]
    public void Progress_returns_null_when_empty()
    {
        Assert.Null(TranslationNotices.Progress([], _ => "x"));
    }

    [Fact]
    public void Progress_formats_active_and_queued_jobs()
    {
        var running = MakeJob("m1", JobState.Running, done: 62, total: 100);
        var queued = MakeJob("m2", JobState.Queued, done: 0, total: 100);
        var notice = TranslationNotices.Progress([queued, running], _ => "最后的守灯人 第 1 季 第 3 集")!;

        Assert.Equal(running.Key, notice.Key);
        Assert.Equal("CineGloss · 正在翻译", notice.Title);
        Assert.Equal("最后的守灯人 第 1 季 第 3 集 · 62%", notice.Text);
        Assert.Equal(62, notice.Percent);
        Assert.Equal("还有 1 个在排队", notice.QueueText);
    }

    [Fact]
    public void Single_job_omits_queue_text_and_wait_changes_title()
    {
        var waiting = TranslationNotices.Progress(
            [MakeJob("m1", JobState.Running, done: 62, total: 100, wait: TranslationWait.Network)],
            _ => "片名")!;

        Assert.Equal("CineGloss · 等待网络", waiting.Title);
        Assert.Equal(62, waiting.Percent);
        Assert.Null(waiting.QueueText);

        var wifi = TranslationNotices.Progress(
            [MakeJob("m1", JobState.Running, done: 15, total: 100, wait: TranslationWait.WiFi)],
            _ => "片名")!;
        Assert.Equal("CineGloss · 等待 Wi-Fi", wifi.Title);
        Assert.Equal(15, wifi.Percent);
    }

    [Fact]
    public void Result_formats_completed_failures_config_error_and_stopped()
    {
        var completed = TranslationNotices.Result(MakeJob("m1", JobState.Completed, 100, 100), "片名")!;
        Assert.Equal("已翻译", completed.Title);
        Assert.Equal("片名", completed.VideoName);
        Assert.Null(completed.Detail);

        var rows = new[]
        {
            new BatchSnapshot("1", 0, 9, TranslationRowKind.Batch, BatchState.Failed, 3, 0, 10, [], TimeSpan.Zero, [], 0),
            new BatchSnapshot("2", 10, 19, TranslationRowKind.Batch, BatchState.Failed, 3, 0, 10, [], TimeSpan.Zero, [], 0),
            new BatchSnapshot("3", 20, 29, TranslationRowKind.Cached, BatchState.Failed, 0, 0, 10, [], TimeSpan.Zero, [], 0),
            new BatchSnapshot("4", 30, 39, TranslationRowKind.Batch, BatchState.Succeeded, 1, 10, 10, [], TimeSpan.Zero, [], 0)
        };
        var failed = TranslationNotices.Result(MakeJob("m1", JobState.CompletedWithFailures, rows: rows), "片名")!;
        Assert.Equal("有 2 批没翻好", failed.Title);
        Assert.Equal("点开可以重试", failed.Detail);

        var config = TranslationNotices.Result(
            MakeJob("m1", JobState.ConfigurationError, error: ChatErrorKind.InsufficientBalance), "片名")!;
        Assert.Equal("翻译已停止", config.Title);
        Assert.Equal("余额不足", config.Detail);

        var stopped = MakeJob("m1", JobState.Stopped);
        Assert.Null(TranslationNotices.Result(stopped, "x"));
    }
}
