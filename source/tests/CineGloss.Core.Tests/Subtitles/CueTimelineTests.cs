using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Tests.Subtitles;

public sealed class CueTimelineTests
{
    private static readonly Cue CueA = new(0, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), "A", null);
    private static readonly Cue CueB = new(1, TimeSpan.FromSeconds(4.5), TimeSpan.FromSeconds(6.5), "B", null);

    [Fact]
    public void ActiveAt_is_start_inclusive_end_exclusive()
    {
        var timeline = new CueTimeline([CueA, CueB]);
        Assert.Equal([CueA], timeline.ActiveAt(TimeSpan.FromSeconds(2)));
        Assert.Empty(timeline.ActiveAt(TimeSpan.FromSeconds(4)));
        Assert.Empty(timeline.ActiveAt(TimeSpan.FromSeconds(4.2)));
    }

    [Fact]
    public void ActiveAt_lists_overlaps_by_start()
    {
        var cueL = new Cue(0, TimeSpan.Zero, TimeSpan.FromSeconds(10), "L", null);
        var cueC = new Cue(1, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(3), "C", null);
        var timeline = new CueTimeline([cueL, cueC]);
        Assert.Equal([cueL, cueC], timeline.ActiveAt(TimeSpan.FromSeconds(2.5)));
    }

    [Fact]
    public void ActiveAt_finds_long_cue_after_many_short_ones()
    {
        var cues = new List<Cue> { new(0, TimeSpan.Zero, TimeSpan.FromSeconds(60), "L", null) };
        for (var i = 0; i < 100; i++)
            cues.Add(new Cue(i + 1, TimeSpan.FromSeconds(i), TimeSpan.FromSeconds(i + 1), $"S{i}", null));
        var timeline = new CueTimeline(cues);

        var active = timeline.ActiveAt(TimeSpan.FromSeconds(55.5));
        Assert.Contains(cues[0], active);
    }

    [Fact]
    public void ReferenceIndex_uses_ten_ms_tolerance()
    {
        var timeline = new CueTimeline([CueA, CueB]);
        Assert.Equal(0, timeline.ReferenceIndex(TimeSpan.FromMilliseconds(1995)));
        Assert.Null(timeline.ReferenceIndex(TimeSpan.FromMilliseconds(1900)));
        Assert.Equal(1, timeline.ReferenceIndex(TimeSpan.FromSeconds(5)));
        Assert.Equal(1, timeline.ReferenceIndex(TimeSpan.FromSeconds(7)));
    }
}
