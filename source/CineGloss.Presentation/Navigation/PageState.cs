using CineGloss.Presentation.Library;

namespace CineGloss.Presentation.Navigation;

/// <summary>The item at the top of a list; Offset is its top edge relative to the viewport, in pixels.</summary>
public sealed record ScrollAnchor(string Key, int Index, int Offset)
{
    /// <summary>Where the anchored item is now; its old place when it is gone, -1 for an empty list.</summary>
    public static int Find(IReadOnlyList<string> keys, ScrollAnchor anchor)
    {
        for (var index = 0; index < keys.Count; index++)
        {
            if (string.Equals(keys[index], anchor.Key, StringComparison.Ordinal))
                return index;
        }
        return Math.Min(anchor.Index, keys.Count - 1);
    }
}

/// <summary>What a browse page needs to look the same when the user comes back to it.</summary>
public sealed record PageState
{
    public ScrollAnchor? Position { get; init; }
    public PosterSort? Sort { get; init; }
    public int? Season { get; init; }
    /// <summary>Positions of the horizontal lists, by section name.</summary>
    public IReadOnlyDictionary<string, ScrollAnchor> Shelves { get; init; } = new Dictionary<string, ScrollAnchor>();
    public string? SearchQuery { get; init; }
    public ScrollAnchor? SearchPosition { get; init; }
}
