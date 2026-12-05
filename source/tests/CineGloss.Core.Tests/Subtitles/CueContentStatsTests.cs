using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Tests.Subtitles;

public sealed class CueContentStatsTests
{
    [Fact]
    public void Counts_lines_and_mixed_cues()
    {
        var stats = CueContentStats.From(new[] { "天黑前\nBefore dark", "<i>LIGHTHOUSE</i>", "們說", "" }
            .Select((text, index) => new Cue(index, TimeSpan.Zero, TimeSpan.Zero, text, null)).ToArray());

        Assert.Equal(new CueContentStats(3, 4, 2, 2, 1, 2, 0), stats);
        Assert.True(stats.LooksChinese);
    }
}
