namespace CineGloss.DictBuilder.Phonetics;

internal static class ReadingOrder
{
    public static IReadOnlyList<string> SortUs(IReadOnlyList<string> us, string? ukFirst)
    {
        if (us.Count == 0)
            return [];

        if (string.IsNullOrEmpty(ukFirst) || us.Count == 1)
            return us.Count <= 2 ? us : [us[0], us[1]];

        var ukNorm = StripForCompare(ukFirst);
        return us
            .Select((reading, index) => (Reading: reading, Distance: EditDistance(StripForCompare(reading), ukNorm), Index: index))
            .OrderBy(static item => item.Distance)
            .ThenBy(static item => item.Index)
            .Take(2)
            .Select(static item => item.Reading)
            .ToArray();
    }

    private static string StripForCompare(string ipa) =>
        ipa.Replace("ˈ", "", StringComparison.Ordinal)
            .Replace("ˌ", "", StringComparison.Ordinal)
            .Replace("ː", "", StringComparison.Ordinal)
            .Replace("r", "", StringComparison.Ordinal);

    private static int EditDistance(string a, string b)
    {
        if (a.Length == 0) return b.Length;
        if (b.Length == 0) return a.Length;

        var prev = new int[b.Length + 1];
        var curr = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
            prev[j] = j;

        for (var i = 1; i <= a.Length; i++)
        {
            curr[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                curr[j] = Math.Min(Math.Min(prev[j] + 1, curr[j - 1] + 1), prev[j - 1] + cost);
            }
            (prev, curr) = (curr, prev);
        }
        return prev[b.Length];
    }
}
