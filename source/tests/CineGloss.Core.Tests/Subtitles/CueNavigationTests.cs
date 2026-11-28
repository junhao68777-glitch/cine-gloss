using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Tests.Subtitles;

public sealed class CueNavigationTests
{
    private static readonly Cue CueA = new(0, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), "A", null);
    private static readonly Cue CueB = new(1, TimeSpan.FromSeconds(4.5), TimeSpan.FromSeconds(6.5), "B", null);
    private static readonly Cue CueC = new(2, TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(9), "C", null);
    private static readonly CueTimeline Timeline = new([CueA, CueB, CueC]);

    [Theory]
    [InlineData(0.0, null, 0, null)]
    [InlineData(1.995, null, 1, 0)]
    [InlineData(3.0, null, 1, 0)]
    [InlineData(4.2, 0, 1, 0)]
    [InlineData(5.0, 0, 2, 1)]
    [InlineData(4.5, 0, 2, 1)]
    [InlineData(9.5, 2, null, 2)]
    public void Navigates_previous_next_and_replay(double seconds, int? expectedPrev, int? expectedNext, int? expectedReplay)
    {
        var pos = TimeSpan.FromSeconds(seconds);
        Assert.Equal(expectedPrev, CueNavigation.Previous(Timeline, pos)?.Index);
        Assert.Equal(expectedNext, CueNavigation.Next(Timeline, pos)?.Index);
        Assert.Equal(expectedReplay, CueNavigation.Replay(Timeline, pos)?.Index);
    }
}
