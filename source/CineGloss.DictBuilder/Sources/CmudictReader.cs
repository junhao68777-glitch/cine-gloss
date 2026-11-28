using CineGloss.Core.Lexicon;
using CineGloss.DictBuilder.Phonetics;

namespace CineGloss.DictBuilder.Sources;

internal static class CmudictReader
{
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Read(TextReader reader)
    {
        var map = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith(';') || trimmed.StartsWith('#'))
                continue;

            var commentIdx = trimmed.IndexOf('#');
            if (commentIdx >= 0)
                trimmed = trimmed[..commentIdx].TrimEnd();

            var sep = trimmed.IndexOfAny([' ', '\t']);
            if (sep <= 0)
                continue;

            var rawWord = StripVariantSuffix(trimmed[..sep]);
            if (rawWord.Length == 0)
                continue;

            var word = WordNormalizer.Normalize(rawWord);
            var ipa = ArpabetToIpa.Convert(trimmed[(sep + 1)..].Trim());
            if (ipa.Length == 0)
                continue;

            if (!map.TryGetValue(word, out var list))
            {
                list = [];
                map[word] = list;
            }
            if (!list.Contains(ipa, StringComparer.Ordinal))
                list.Add(ipa);
        }

        return map.ToDictionary(
            static kv => kv.Key,
            static kv => (IReadOnlyList<string>)kv.Value,
            StringComparer.Ordinal);
    }

    private static string StripVariantSuffix(string word)
    {
        if (word.EndsWith(')'))
        {
            var open = word.LastIndexOf('(');
            if (open > 0)
                return word[..open];
        }
        return word;
    }
}
