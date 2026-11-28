using System.Text;

namespace CineGloss.DictBuilder.Phonetics;

internal static class Syllabifier
{
    private static readonly HashSet<string> TwoConsonantOnsets = new(StringComparer.Ordinal)
    {
        "pl", "pr", "bl", "br", "tr", "dr", "kl", "kr", "ɡl", "ɡr",
        "fl", "fr", "θr", "ʃr",
        "sp", "st", "sk", "sm", "sn", "sl", "sw",
        "tw", "dw", "kw", "ɡw", "θw",
        "pj", "bj", "tj", "dj", "kj", "ɡj", "mj", "nj", "fj", "vj", "hj", "lj", "sj",
    };

    private static readonly HashSet<string> ThreeConsonantOnsets = new(StringComparer.Ordinal)
    {
        "spl", "spr", "str", "skr", "skw", "spj", "stj", "skj",
    };

    public static string Render(IReadOnlyList<Phone> phones)
    {
        if (phones.Count == 0)
            return "";

        var vowelIndices = new List<int>();
        for (var i = 0; i < phones.Count; i++)
        {
            if (phones[i].IsVowel)
                vowelIndices.Add(i);
        }

        if (vowelIndices.Count <= 1)
            return string.Concat(phones.Select(static p => p.Symbol));

        var stressBefore = new Dictionary<int, char>();
        for (var k = 0; k < vowelIndices.Count; k++)
        {
            var vi = vowelIndices[k];
            var stress = phones[vi].Stress;
            if (stress == 0)
                continue;
            if (k == vowelIndices.Count - 1 && stress == 2)
                continue;

            int onsetStart;
            if (k == 0)
            {
                onsetStart = 0;
            }
            else
            {
                var prevVi = vowelIndices[k - 1];
                var consonantCount = vi - prevVi - 1;
                var matched = 0;
                if (consonantCount >= 3 &&
                    ThreeConsonantOnsets.Contains(phones[vi - 3].Symbol + phones[vi - 2].Symbol + phones[vi - 1].Symbol))
                {
                    matched = 3;
                }
                else if (consonantCount >= 2 &&
                         TwoConsonantOnsets.Contains(phones[vi - 2].Symbol + phones[vi - 1].Symbol))
                {
                    matched = 2;
                }
                else if (consonantCount >= 1 && phones[vi - 1].Symbol != "ŋ")
                {
                    matched = 1;
                }

                onsetStart = vi - matched;
            }

            stressBefore[onsetStart] = stress == 1 ? 'ˈ' : 'ˌ';
        }

        var sb = new StringBuilder();
        for (var i = 0; i < phones.Count; i++)
        {
            if (stressBefore.TryGetValue(i, out var mark))
                sb.Append(mark);
            sb.Append(phones[i].Symbol);
        }
        return sb.ToString();
    }
}
