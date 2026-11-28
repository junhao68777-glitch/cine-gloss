namespace CineGloss.Core.Subtitles;

public sealed class CueTimeAligner
{
    public static readonly TimeSpan Threshold = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan MaxMatchDistance = TimeSpan.FromSeconds(10);

    private readonly IReadOnlyList<(int Index, TimeSpan Start, string NormalizedText)> _entries;
    private readonly HashSet<int> _observedIndices = [];
    private readonly List<TimeSpan> _samples = [];

    public CueTimeAligner(IReadOnlyList<Cue> cues)
    {
        _entries = cues.Select(c => (c.Index, c.Start, Normalize(c.Text))).ToArray();
    }

    public TimeSpan? Offset { get; private set; }

    public bool Observe(TimeSpan engineStart, string engineText)
    {
        if (Offset.HasValue)
            return false;

        var target = Normalize(engineText);
        if (target.Length == 0)
            return false;

        int? bestIndex = null;
        TimeSpan bestDiff = default;
        long bestAbsTicks = long.MaxValue;

        foreach (var (index, start, normalized) in _entries)
        {
            if (!string.Equals(normalized, target, StringComparison.Ordinal))
                continue;
            var diff = engineStart - start;
            var abs = Math.Abs(diff.Ticks);
            if (abs > MaxMatchDistance.Ticks || abs >= bestAbsTicks)
                continue;
            bestIndex = index;
            bestDiff = diff;
            bestAbsTicks = abs;
        }

        if (bestIndex is not { } matched || !_observedIndices.Add(matched))
            return false;

        _samples.Add(bestDiff);
        if (_samples.Count < 3)
            return false;

        _samples.Sort();
        Offset = _samples[1];
        return true;
    }

    public static IReadOnlyList<Cue> Shift(IReadOnlyList<Cue> cues, TimeSpan offset) =>
        cues.Select(c => c with { Start = c.Start + offset, End = c.End + offset }).ToArray();

    private static string Normalize(string text) =>
        CueText.ForDisplay(text).ReplaceLineEndings(" ").Replace('\n', ' ').Trim();
}
