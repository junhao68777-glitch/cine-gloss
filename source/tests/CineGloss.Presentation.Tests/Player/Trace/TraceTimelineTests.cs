using CineGloss.Presentation.Player.Translation.Trace;
using Xunit;

namespace CineGloss.Presentation.Tests.Player.Trace;

public sealed class TraceTimelineTests
{
    [Fact]
    public void Success_steps()
    {
        var steps = TraceTimeline.For(TraceSamples.Success());

        Assert.Equal(
            ["组装请求", "发出请求", "收到第一段数据", "接收译文", "结束", "解析", "逐条校验", "写入缓存"],
            steps.Select(s => s.Title));
        Assert.Equal("接收译文", Assert.Single(steps, s => s.ShowArrivals).Title);
        Assert.Contains("**本批 3 条**", steps[0].Text);
        Assert.Contains("不含字母，不发给模型", steps[0].Text);
    }

    [Fact]
    public void Failure_and_cancel()
    {
        var errSteps = TraceTimeline.For(TraceSamples.Http429());
        Assert.Equal("请求失败", errSteps[^1].Title);
        Assert.Equal("bad", errSteps[^1].Style);
        Assert.Contains("HTTP 429", errSteps[^1].Text);

        var cancelSteps = TraceTimeline.For(TraceSamples.Cancelled());
        Assert.Equal("已取消", cancelSteps[^1].Title);
        Assert.Equal("plain", cancelSteps[^1].Style);

        var truncSteps = TraceTimeline.For(TraceSamples.Truncated());
        Assert.Contains(truncSteps, s => s.Title == "结束" && s.Style == "warn");
        Assert.Equal("截断并拆分", truncSteps[^1].Title);

        var (first, _) = TraceSamples.RepairFirst();
        var repSteps = TraceTimeline.For(first);
        var writeStep = Assert.Single(repSteps, s => s.Title == "写入缓存");
        Assert.Contains("马上发修补请求（第 2 次尝试）", writeStep.Text);
        Assert.Equal("warn", writeStep.Style);
    }
}
