using CineGloss.Presentation.Player.Translation.Trace;
using Xunit;

namespace CineGloss.Presentation.Tests.Player.Trace;

public sealed class TraceStatsTests
{
    [Fact]
    public void Six_tiles()
    {
        var rec = TraceSamples.Success();
        var stats = TraceStats.For(rec);

        Assert.Equal(["模型", "思考强度", "用时", "输入", "输出", "思考"], stats.Select(s => s.Label));
        Assert.Equal("3,912 tokens", stats[3].Value);
        Assert.Equal("缓存命中 2,880（74%）", stats[3].Note);
        Assert.Equal("上限 2,688", stats[4].Note);
        Assert.Equal("none", stats[1].Value);
        Assert.Equal("reasoning_effort = \"none\"", stats[1].Note);
        Assert.Equal("未提供", stats[5].Value);
        Assert.Equal("服务没有返回思考用量", stats[5].Note);

        var noEffort = rec with { Config = rec.Config with { ReasoningEffort = null } };
        var noEffortStats = TraceStats.For(noEffort);
        Assert.Equal("跟随服务默认", noEffortStats[1].Value);
        Assert.Equal("不发送", noEffortStats[1].Note);

        var noUsage = rec with { Response = rec.Response! with { Usage = null } };
        var noUsageStats = TraceStats.For(noUsage);
        Assert.Equal("未提供", noUsageStats[3].Value);
        Assert.Equal("未提供", noUsageStats[4].Value);
        Assert.Equal("未提供", noUsageStats[5].Value);
    }
}
