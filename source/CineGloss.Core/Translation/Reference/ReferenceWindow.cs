using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Translation.Reference;

public sealed class ReferenceWindow
{
    private static readonly TimeSpan Padding = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan MinimumOverlap = TimeSpan.FromMilliseconds(200);

    private ReferenceWindow(IReadOnlyList<ReferenceCue> cues, IReadOnlyDictionary<int, IReadOnlyList<int>> refsByCue)
    {
        Cues = cues;
        RefsByCue = refsByCue;
    }

    public static ReferenceWindow Empty { get; } = new([], new Dictionary<int, IReadOnlyList<int>>());
    public IReadOnlyList<ReferenceCue> Cues { get; }
    public IReadOnlyDictionary<int, IReadOnlyList<int>> RefsByCue { get; }
    public bool IsEmpty => Cues.Count == 0;

    public static ReferenceWindow Select(PreparedReference reference, IReadOnlyList<Cue> items)
    {
        if (items.Count == 0)
            return Empty;

        var (start, end) = TimeRange(items);
        var window = reference.Cues.Where(cue => cue.End > start && cue.Start < end).OrderBy(cue => cue.Rid).ToArray();
        if (window.Length == 0)
            return Empty;

        var hints = new Dictionary<int, IReadOnlyList<int>>();
        foreach (var item in items)
        {
            var refs = window.Where(cue => Overlaps(item, cue)).Select(cue => cue.Rid).ToArray();
            if (refs.Length > 0)
                hints.Add(item.Index, refs);
        }

        var cap = Math.Max(10, 3 * items.Count);
        if (window.Length <= cap)
            return new ReferenceWindow(window, hints);

        var referenced = hints.Values.SelectMany(rids => rids).ToHashSet();
        var center = Midpoint(start, end);
        var nearest = window.Where(cue => !referenced.Contains(cue.Rid))
            .OrderBy(cue => Math.Abs(Midpoint(cue.Start, cue.End) - center))
            .Take(Math.Max(0, cap - referenced.Count));
        var kept = window.Where(cue => referenced.Contains(cue.Rid)).Concat(nearest).OrderBy(cue => cue.Rid).ToArray();
        return new ReferenceWindow(kept, hints);
    }

    internal static (TimeSpan Start, TimeSpan End) TimeRange(IReadOnlyList<Cue> items) =>
        (items.Min(cue => cue.Start) - Padding, items.Max(cue => cue.End) + Padding);

    private static bool Overlaps(Cue item, ReferenceCue cue) =>
        Math.Min(item.End.Ticks, cue.End.Ticks) - Math.Max(item.Start.Ticks, cue.Start.Ticks) >= MinimumOverlap.Ticks;

    private static long Midpoint(TimeSpan start, TimeSpan end) => start.Ticks + (end.Ticks - start.Ticks) / 2;
}
