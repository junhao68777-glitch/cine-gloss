using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Requests;

namespace CineGloss.Core.Translation.Reference;

public sealed record OffsetEstimate(TimeSpan Offset, double MatchRatio, bool Usable);

public static class ReferenceOffsetEstimator
{
    private static readonly TimeSpan SearchRadius = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan StartTolerance = TimeSpan.FromMilliseconds(300);

    public static OffsetEstimate Estimate(IReadOnlyList<Cue> english, IReadOnlyList<ReferenceCue> reference)
    {
        var items = english.Where(cue => !TranslationItems.IsPassthrough(cue.Text)).ToArray();
        if (items.Length == 0 || reference.Count == 0)
            return new(TimeSpan.Zero, 0, false);

        var ordered = reference.OrderBy(cue => cue.Start).ToArray();
        var starts = ordered.Select(cue => cue.Start.Ticks).ToArray();
        var longest = ordered.Max(cue => cue.End - cue.Start);
        var candidate = CandidateOffset(items, starts);
        var zeroMatches = CountMatches(items, ordered, starts, longest, TimeSpan.Zero);
        var candidateMatches = candidate == TimeSpan.Zero
            ? zeroMatches
            : CountMatches(items, ordered, starts, longest, candidate);
        var useCandidate = 100L * (candidateMatches - zeroMatches) >= 3L * items.Length;
        var matches = useCandidate ? candidateMatches : zeroMatches;
        return new(useCandidate ? candidate : TimeSpan.Zero, (double)matches / items.Length, 5L * matches >= 4L * items.Length);
    }

    private static TimeSpan CandidateOffset(Cue[] items, long[] starts)
    {
        var bins = new Dictionary<long, List<long>>();
        foreach (var cue in items)
        {
            var first = LowerBound(starts, cue.Start - SearchRadius);
            var last = cue.Start + SearchRadius;
            for (var i = first; i < starts.Length && starts[i] <= last.Ticks; i++)
            {
                var difference = starts[i] - cue.Start.Ticks;
                var bin = (long)Math.Floor(difference / (100.0 * TimeSpan.TicksPerMillisecond));
                if (!bins.TryGetValue(bin, out var values))
                    bins.Add(bin, values = []);
                values.Add(difference);
            }
        }

        if (bins.Count == 0)
            return TimeSpan.Zero;

        var peak = bins.OrderByDescending(bin => bin.Value.Count)
            .ThenBy(bin => Math.Abs(bin.Key)).ThenBy(bin => bin.Key).First().Key;
        var neighbourhood = new[] { peak - 1, peak, peak + 1 }
            .SelectMany(bin => bins.GetValueOrDefault(bin) ?? []).Order().ToArray();
        var median = (neighbourhood[(neighbourhood.Length - 1) / 2] + neighbourhood[neighbourhood.Length / 2]) / 2;
        return TimeSpan.FromTicks(-median);
    }

    private static int CountMatches(Cue[] items, ReferenceCue[] reference, long[] starts, TimeSpan longest, TimeSpan offset)
    {
        var lookBehind = longest > StartTolerance ? longest : StartTolerance;
        var matches = 0;
        foreach (var cue in items)
        {
            var englishStart = cue.Start - offset;
            var englishEnd = cue.End - offset;
            var last = englishEnd > englishStart + StartTolerance ? englishEnd : englishStart + StartTolerance;
            for (var i = LowerBound(starts, englishStart - lookBehind); i < starts.Length && starts[i] <= last.Ticks; i++)
            {
                var line = reference[i];
                var overlap = Math.Min(englishEnd.Ticks, line.End.Ticks) - Math.Max(englishStart.Ticks, line.Start.Ticks);
                var shorter = Math.Min((englishEnd - englishStart).Ticks, (line.End - line.Start).Ticks);
                if (Math.Abs((line.Start - englishStart).Ticks) <= StartTolerance.Ticks
                    || (overlap > 0 && overlap * 2 >= shorter))
                {
                    matches++;
                    break;
                }
            }
        }

        return matches;
    }

    private static int LowerBound(long[] starts, TimeSpan time)
    {
        var index = Array.BinarySearch(starts, time.Ticks);
        if (index < 0)
            return ~index;
        while (index > 0 && starts[index - 1] == time.Ticks)
            index--;
        return index;
    }
}
