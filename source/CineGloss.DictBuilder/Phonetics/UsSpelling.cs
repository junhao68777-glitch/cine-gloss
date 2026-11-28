namespace CineGloss.DictBuilder.Phonetics;

internal static class UsSpelling
{
    private static readonly string[] OurSuffixes = ["", "s", "ed", "ing", "er", "ers", "able", "ite", "ful", "less"];
    private static readonly (string Uk, string Us)[] IseSuffixes =
    [
        ("isation", "ization"),
        ("ising", "izing"),
        ("ised", "ized"),
        ("ises", "izes"),
        ("ise", "ize"),
    ];
    private static readonly (string Uk, string Us)[] YseSuffixes =
    [
        ("ysing", "yzing"),
        ("ysed", "yzed"),
        ("yses", "yzes"),
        ("yse", "yze"),
    ];
    private static readonly (string Uk, string Us)[] EllSuffixes =
    [
        ("elled", "eled"),
        ("elling", "eling"),
        ("eller", "eler"),
    ];
    private static readonly Dictionary<string, string> WordMap = new(StringComparer.Ordinal)
    {
        ["gaol"] = "jail",
        ["grey"] = "gray",
        ["plough"] = "plow",
        ["tyre"] = "tire",
        ["cheque"] = "check",
        ["aeroplane"] = "airplane",
        ["aluminium"] = "aluminum",
        ["kerb"] = "curb",
        ["pyjamas"] = "pajamas",
        ["draught"] = "draft",
        ["storey"] = "story",
    };

    public static IEnumerable<string> Candidates(string word)
    {
        if (string.IsNullOrEmpty(word))
            yield break;

        var seen = new HashSet<string>(StringComparer.Ordinal) { word };

        foreach (var suffix in OurSuffixes)
        {
            var uk = "our" + suffix;
            if (word.Length > uk.Length && word.EndsWith(uk, StringComparison.Ordinal))
            {
                var cand = word[..^uk.Length] + "or" + suffix;
                if (seen.Add(cand))
                    yield return cand;
            }
        }

        foreach (var (uk, us) in IseSuffixes)
        {
            if (word.Length > uk.Length && word.EndsWith(uk, StringComparison.Ordinal))
            {
                var cand = word[..^uk.Length] + us;
                if (seen.Add(cand))
                    yield return cand;
            }
        }

        foreach (var (uk, us) in YseSuffixes)
        {
            if (word.Length > uk.Length && word.EndsWith(uk, StringComparison.Ordinal))
            {
                var cand = word[..^uk.Length] + us;
                if (seen.Add(cand))
                    yield return cand;
            }
        }

        if (word.Length > 3 && word.EndsWith("tre", StringComparison.Ordinal))
        {
            var cand = word[..^3] + "ter";
            if (seen.Add(cand))
                yield return cand;
        }
        else if (word.Length > 4 && word.EndsWith("tres", StringComparison.Ordinal))
        {
            var cand = word[..^4] + "ters";
            if (seen.Add(cand))
                yield return cand;
        }

        if (word.Length > 4 && word.EndsWith("ence", StringComparison.Ordinal))
        {
            var cand = word[..^4] + "ense";
            if (seen.Add(cand))
                yield return cand;
        }

        if (word.Length > 4 && word.EndsWith("ogue", StringComparison.Ordinal))
        {
            var cand = word[..^4] + "og";
            if (seen.Add(cand))
                yield return cand;
        }

        foreach (var (uk, us) in EllSuffixes)
        {
            if (word.Length > uk.Length && word.EndsWith(uk, StringComparison.Ordinal))
            {
                var cand = word[..^uk.Length] + us;
                if (seen.Add(cand))
                    yield return cand;
            }
        }

        if (word.Length >= 2 && word[^1] == 'l' && IsVowel(word[^2]))
        {
            var cand = word + "l";
            if (seen.Add(cand))
                yield return cand;
        }

        if (word.Contains("ae", StringComparison.Ordinal))
        {
            var cand = word.Replace("ae", "e", StringComparison.Ordinal);
            if (seen.Add(cand))
                yield return cand;
        }

        if (word.Contains("oe", StringComparison.Ordinal))
        {
            var cand = word.Replace("oe", "e", StringComparison.Ordinal);
            if (seen.Add(cand))
                yield return cand;
        }

        if (word.Length > 3 && word.EndsWith("mme", StringComparison.Ordinal))
        {
            var cand = word[..^3] + "m";
            if (seen.Add(cand))
                yield return cand;
        }

        if (word is "mould" or "smoulder")
        {
            var cand = word.Replace("ou", "o", StringComparison.Ordinal);
            if (seen.Add(cand))
                yield return cand;
        }

        if (WordMap.TryGetValue(word, out var mapped) && seen.Add(mapped))
            yield return mapped;
    }

    private static bool IsVowel(char c) => c is 'a' or 'e' or 'i' or 'o' or 'u';
}
