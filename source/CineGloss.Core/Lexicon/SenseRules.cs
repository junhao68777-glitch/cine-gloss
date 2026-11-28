namespace CineGloss.Core.Lexicon;

internal static class SenseRules
{
    public static IReadOnlyList<string> Own(WordEntry surface, string lemma)
    {
        if (surface.Senses.Count == 0)
            return [];

        var marker = lemma + "的";
        List<string>? result = null;
        foreach (var sense in surface.Senses)
        {
            if (sense.TrimStart().StartsWith('['))
                continue;
            if (sense.Contains(marker, StringComparison.OrdinalIgnoreCase))
                continue;
            result ??= [];
            result.Add(sense);
        }
        return result ?? (IReadOnlyList<string>)[];
    }
}
