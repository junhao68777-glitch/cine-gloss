namespace CineGloss.Core.Input;

/// <summary>
/// Pointing areas for subtitle words: within a line each word reaches to the midpoint of the gap to
/// its neighbours and spans the whole line height; the first and last word of a line reach 8 px further.
/// </summary>
public static class WordHitAreas
{
    public const double LineEndMargin = 8;
    private const double SameLineTolerance = 2;

    /// <summary>Returns one area per word, in the same order as <paramref name="words"/>.</summary>
    public static IReadOnlyList<CursorBox> Build(IReadOnlyList<CursorBox> words)
    {
        var areas = new CursorBox[words.Count];
        foreach (var line in GroupLines(words))
        {
            var top = line.Min(i => words[i].Top);
            var bottom = line.Max(i => words[i].Bottom);
            var ordered = line.OrderBy(i => words[i].Left).ToArray();
            for (var k = 0; k < ordered.Length; k++)
            {
                var word = words[ordered[k]];
                var left = k == 0 ? word.Left - LineEndMargin : (words[ordered[k - 1]].Right + word.Left) / 2;
                var right = k == ordered.Length - 1 ? word.Right + LineEndMargin : (word.Right + words[ordered[k + 1]].Left) / 2;
                areas[ordered[k]] = new CursorBox(left, top, right, bottom);
            }
        }
        return areas;
    }

    /// <summary>Index of the first area containing the point (edges included), or null.</summary>
    public static int? Find(double x, double y, IReadOnlyList<CursorBox> areas)
    {
        for (var i = 0; i < areas.Count; i++)
        {
            var area = areas[i];
            if (x >= area.Left && x <= area.Right && y >= area.Top && y <= area.Bottom)
                return i;
        }
        return null;
    }

    /// <summary>Touch-friendly hit test: picks the nearest line within <paramref name="tolerance"/>, then the nearest word on that line.</summary>
    public static int? FindNearest(double x, double y, IReadOnlyList<CursorBox> words, double tolerance)
    {
        if (words.Count == 0)
            return null;

        List<int>? bestLine = null;
        var bestDistance = double.PositiveInfinity;
        foreach (var line in GroupLines(words))
        {
            var top = line.Min(i => words[i].Top);
            var bottom = line.Max(i => words[i].Bottom);
            var distance = y < top ? top - y : y > bottom ? y - bottom : 0;
            if (distance <= tolerance && distance < bestDistance)
            {
                bestDistance = distance;
                bestLine = line;
            }
        }

        if (bestLine is null)
            return null;

        var ordered = bestLine.OrderBy(i => words[i].Left).ToArray();
        for (var k = 0; k < ordered.Length; k++)
        {
            var word = words[ordered[k]];
            var left = k == 0 ? word.Left - tolerance : (words[ordered[k - 1]].Right + word.Left) / 2;
            var right = k == ordered.Length - 1 ? word.Right + tolerance : (word.Right + words[ordered[k + 1]].Left) / 2;
            if (x >= left && x <= right)
                return ordered[k];
        }
        return null;
    }

    private static List<List<int>> GroupLines(IReadOnlyList<CursorBox> words)
    {
        var lines = new List<List<int>>();
        for (var i = 0; i < words.Count; i++)
        {
            var line = lines.FirstOrDefault(l => Math.Abs(words[l[0]].Top - words[i].Top) < SameLineTolerance);
            if (line is null)
                lines.Add([i]);
            else
                line.Add(i);
        }
        return lines;
    }
}
