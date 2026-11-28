namespace CineGloss.Core.Lexicon;

internal static class InflectionRules
{
    public static IEnumerable<string> Candidates(string word)
    {
        if (word.Length > 3 && word.EndsWith("ies", StringComparison.Ordinal))
            yield return word[..^3] + "y";

        if (word.Length > 3 && word.EndsWith("ied", StringComparison.Ordinal))
            yield return word[..^3] + "y";

        if (word.Length > 3 && word.EndsWith("ing", StringComparison.Ordinal))
        {
            var stem = word[..^3];
            yield return stem;
            yield return stem + "e";
            if (HasDoubledFinalConsonant(stem))
                yield return stem[..^1];
        }

        if (word.Length > 2 && word.EndsWith("ed", StringComparison.Ordinal))
        {
            var stem = word[..^2];
            yield return stem;
            yield return stem + "e";
            if (HasDoubledFinalConsonant(stem))
                yield return stem[..^1];
        }

        if (word.Length > 2 && word.EndsWith("es", StringComparison.Ordinal))
            yield return word[..^2];

        if (word.Length > 1 && word.EndsWith('s'))
            yield return word[..^1];
    }

    private static bool HasDoubledFinalConsonant(string stem)
    {
        if (stem.Length < 2)
            return false;
        var last = stem[^1];
        return last == stem[^2] && IsConsonant(last);
    }

    private static bool IsConsonant(char c) =>
        c is >= 'a' and <= 'z' && c is not ('a' or 'e' or 'i' or 'o' or 'u');
}
