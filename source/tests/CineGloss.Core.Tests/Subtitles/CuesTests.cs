using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Tests.Subtitles;

public sealed class CuesTests
{
    [Fact]
    public void Build_sorts_by_start_and_keeps_input_order_for_ties()
    {
        var start = TimeSpan.FromSeconds(1);
        var end = TimeSpan.FromSeconds(4);
        var cues = Cues.Build([new(TimeSpan.FromSeconds(3), end, "c", null),
            new(start, end, "a1", null), new(start, end, "a2", null)]);

        Assert.Equal(["a1", "a2", "c"], cues.Select(cue => cue.Text));
        Assert.Equal([0, 1, 2], cues.Select(cue => cue.Index));
    }

    [Fact]
    public void End_before_start_is_clamped()
    {
        var start = TimeSpan.FromSeconds(5);
        var cue = Assert.Single(Cues.Build([new(start, TimeSpan.FromSeconds(4), "Hi", null)]));

        Assert.Equal(start, cue.Start);
        Assert.Equal(start, cue.End);
    }
}
