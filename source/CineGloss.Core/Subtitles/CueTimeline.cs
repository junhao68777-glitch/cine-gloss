namespace CineGloss.Core.Subtitles;

public sealed class CueTimeline
{
    private static readonly TimeSpan ReferenceTolerance = TimeSpan.FromMilliseconds(10);
    private readonly long[] _prefixMaxEndTicks;

    public CueTimeline(IReadOnlyList<Cue> cues)
    {
        Cues = cues;
        _prefixMaxEndTicks = new long[cues.Count];
        long max = long.MinValue;
        for (var i = 0; i < cues.Count; i++)
        {
            if (cues[i].End.Ticks > max)
                max = cues[i].End.Ticks;
            _prefixMaxEndTicks[i] = max;
        }
    }

    public IReadOnlyList<Cue> Cues { get; }

    public IReadOnlyList<Cue> ActiveAt(TimeSpan position)
    {
        if (Cues.Count == 0)
            return [];

        var posTicks = position.Ticks;
        var last = UpperBoundStart(posTicks);
        if (last < 0)
            return [];

        List<Cue>? matched = null;
        for (var i = last; i >= 0; i--)
        {
            if (_prefixMaxEndTicks[i] <= posTicks)
                break;
            if (Cues[i].End.Ticks > posTicks)
            {
                matched ??= [];
                matched.Add(Cues[i]);
            }
        }
        if (matched is null)
            return [];
        matched.Reverse();
        return matched;
    }

    public int? ReferenceIndex(TimeSpan position)
    {
        if (Cues.Count == 0)
            return null;
        var index = UpperBoundStart((position + ReferenceTolerance).Ticks);
        return index >= 0 ? index : null;
    }

    private int UpperBoundStart(long ticks)
    {
        var lo = 0;
        var hi = Cues.Count - 1;
        var result = -1;
        while (lo <= hi)
        {
            var mid = lo + ((hi - lo) >> 1);
            if (Cues[mid].Start.Ticks <= ticks)
            {
                result = mid;
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }
        return result;
    }
}
