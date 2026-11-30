using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Player.Subtitles;

namespace CineGloss.Presentation.Tests.Player;

public sealed class CueStripWindowTests
{
    private static readonly Cue[] Cues =
    [
        Cue(0, 20, 25), Cue(1, 29, 32), Cue(2, 59, 62), Cue(3, 89, 91), Cue(4, 95, 96)
    ];

    private static Cue Cue(int index, double start, double end) =>
        new(index, TimeSpan.FromSeconds(start), TimeSpan.FromSeconds(end), $"cue {index}", null);

    private static IReadOnlyList<CueStripSegment> At(double seconds) =>
        CueStripWindow.Build(Cues, TimeSpan.FromSeconds(seconds), CueStripWindow.HalfSpan);

    [Fact]
    public void Includes_only_cues_intersecting_window() =>
        Assert.Equal([1, 2, 3], At(60).Select(s => s.CueIndex).ToArray());

    [Fact]
    public void Positions_are_fractions_clipped_to_window()
    {
        var segments = At(60);
        Assert.Equal(0, segments[0].Start);
        Assert.Equal((32.0 - 30) / 60, segments[0].End, 6);
        Assert.Equal(29.0 / 60, segments[1].Start, 6);
    }

    [Fact]
    public void Marks_cue_containing_now_as_current() =>
        Assert.Equal([false, true, false], At(60).Select(s => s.IsCurrent).ToArray());

    [Fact]
    public void Empty_when_no_cues() =>
        Assert.Empty(CueStripWindow.Build([], TimeSpan.FromSeconds(60), CueStripWindow.HalfSpan));
}
