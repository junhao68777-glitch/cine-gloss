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

    [Fact]
    public void Validation_folds_details_when_more_than_five_items()
    {
        var sample = TraceSamples.Success();
        var repairedCues = Enumerable.Range(10, 7)
            .Select(i => new CineGloss.Core.Translation.Tracing.TraceCue(
                i,
                CineGloss.Core.Translation.Tracing.CueOutcome.Repaired,
                null,
                "译文",
                "译\n文",
                2,
                1,
                [],
                []))
            .ToArray();
        var record = sample with
        {
            Result = sample.Result with { Cues = repairedCues }
        };

        var steps = TraceTimeline.For(record);
        var validate = Assert.Single(steps, s => s.Title == "逐条校验");
        Assert.Equal("7 条换行不一致，已自动修复后合格。", validate.Text);
        var detail = Assert.Single(validate.Details!);
        Assert.Equal("已自动修复明细（7 条）", detail.Summary);
        Assert.Equal(7, detail.Items.Count);
        Assert.Equal("第 11 条换行不一致，已自动修复后合格", detail.Items[0]);
        Assert.Equal("第 17 条换行不一致，已自动修复后合格", detail.Items[^1]);
    }

    [Fact]
    public void Validation_inlines_details_when_five_or_fewer_items()
    {
        var sample = TraceSamples.Success();
        var repairedCues = Enumerable.Range(10, 5)
            .Select(i => new CineGloss.Core.Translation.Tracing.TraceCue(
                i,
                CineGloss.Core.Translation.Tracing.CueOutcome.Repaired,
                null,
                "译文",
                "译\n文",
                2,
                1,
                [],
                []))
            .ToArray();
        var record = sample with
        {
            Result = sample.Result with { Cues = repairedCues }
        };

        var steps = TraceTimeline.For(record);
        var validate = Assert.Single(steps, s => s.Title == "逐条校验");
        Assert.Null(validate.Details);
        Assert.Contains("第 11 条换行不一致，已自动修复后合格", validate.Text);
        Assert.Contains("第 15 条换行不一致，已自动修复后合格", validate.Text);
    }

    [Fact]
    public void Missing_more_than_five_cues_does_not_duplicate_unit()
    {
        var sample = TraceSamples.Success();
        var missingCues = Enumerable.Range(10, 6)
            .Select(i => new CineGloss.Core.Translation.Tracing.TraceCue(
                i,
                CineGloss.Core.Translation.Tracing.CueOutcome.Missing,
                CineGloss.Core.Translation.Validation.CueFailureReason.Missing,
                null,
                null,
                1,
                null,
                [],
                []))
            .ToArray();
        var record = sample with
        {
            Result = sample.Result with { Cues = missingCues }
        };

        var steps = TraceTimeline.For(record);
        var validate = Assert.Single(steps, s => s.Title == "逐条校验");
        Assert.Equal("**第 11、12、13、14、15 等 6 条缺失**。", validate.Text);
        Assert.DoesNotContain("条 条", validate.Text);
        var detail = Assert.Single(validate.Details!);
        Assert.Equal("缺失条目明细（6 条）", detail.Summary);
        Assert.Equal(6, detail.Items.Count);
    }
}
