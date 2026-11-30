using CineGloss.Core.Subtitles;

namespace CineGloss.Presentation.Player.Subtitles;

/// <summary>One cue on the strip; <see cref="Start"/> and <see cref="End"/> are fractions (0..1) of the window.</summary>
public sealed record CueStripSegment(int CueIndex, double Start, double End, bool IsCurrent);

/// <summary>Picks the cues around the playback position for the cue strip under the progress bar.</summary>
public static class CueStripWindow
{
    public static readonly TimeSpan HalfSpan = TimeSpan.FromSeconds(30);

    /// <param name="cues">Cues sorted by start time.</param>
    public static IReadOnlyList<CueStripSegment> Build(IReadOnlyList<Cue> cues, TimeSpan now, TimeSpan halfSpan)
    {
        if (cues.Count == 0 || halfSpan <= TimeSpan.Zero)
            return [];

        var windowStart = now - halfSpan;
        var windowEnd = now + halfSpan;
        var span = (windowEnd - windowStart).TotalMilliseconds;

        // First cue starting at or after the window start, then back over earlier cues still reaching into it.
        int lo = 0, hi = cues.Count;
        while (lo < hi)
        {
            var mid = (lo + hi) / 2;
            if (cues[mid].Start < windowStart)
                lo = mid + 1;
            else
                hi = mid;
        }
        while (lo > 0 && cues[lo - 1].End > windowStart)
            lo--;

        var segments = new List<CueStripSegment>();
        for (var i = lo; i < cues.Count && cues[i].Start < windowEnd; i++)
        {
            var cue = cues[i];
            if (cue.End <= windowStart)
                continue;
            var start = Math.Max(0, (cue.Start - windowStart).TotalMilliseconds / span);
            var end = Math.Min(1, (cue.End - windowStart).TotalMilliseconds / span);
            segments.Add(new CueStripSegment(cue.Index, start, end, cue.Start <= now && now < cue.End));
        }
        return segments;
    }
}
