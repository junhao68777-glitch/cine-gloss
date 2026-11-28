namespace CineGloss.Core.Subtitles;

public static class CueNavigation
{
    public static readonly TimeSpan Tolerance = TimeSpan.FromMilliseconds(10);

    public static Cue? Previous(CueTimeline timeline, TimeSpan position)
    {
        if (timeline.ReferenceIndex(position) is not { } index)
            return null;
        var reference = timeline.Cues[index];
        if (position < reference.End)
            return index > 0 ? timeline.Cues[index - 1] : null;
        return reference;
    }

    public static Cue? Next(CueTimeline timeline, TimeSpan position)
    {
        if (timeline.Cues.Count == 0)
            return null;
        if (timeline.ReferenceIndex(position) is not { } index)
            return timeline.Cues[0];
        return index + 1 < timeline.Cues.Count ? timeline.Cues[index + 1] : null;
    }

    public static Cue? Replay(CueTimeline timeline, TimeSpan position) =>
        timeline.ReferenceIndex(position) is { } index ? timeline.Cues[index] : null;
}
