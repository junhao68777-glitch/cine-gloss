using System.Text;

namespace CineGloss.DictBuilder.Phonetics;

internal static class EcdictPhonetic
{
    public static string? Convert(string phonetic)
    {
        if (string.IsNullOrWhiteSpace(phonetic))
            return null;

        var s = phonetic.Trim();
        var cut = s.Length;
        foreach (var marker in new[] { "; ", ". ", "(for" })
        {
            var idx = s.IndexOf(marker, StringComparison.Ordinal);
            if (idx >= 0 && idx < cut)
                cut = idx;
        }
        s = s[..cut].Trim();
        if (s.Length == 0)
            return null;

        s = s.Replace('ә', 'ə')
            .Replace(':', 'ː')
            .Replace('\'', 'ˈ')
            .Replace(',', 'ˌ')
            .Replace('.', 'ˌ')
            .Replace('g', 'ɡ');

        if (s.Contains('ɪ') || s.Contains('ʊ'))
            return s;

        s = s.Replace("ɒː", "ɔː", StringComparison.Ordinal)
            .Replace("əː", "ɜː", StringComparison.Ordinal)
            .Replace("ai", "aɪ", StringComparison.Ordinal)
            .Replace("ei", "eɪ", StringComparison.Ordinal)
            .Replace("au", "aʊ", StringComparison.Ordinal)
            .Replace("əu", "əʊ", StringComparison.Ordinal)
            .Replace("ɔi", "ɔɪ", StringComparison.Ordinal)
            .Replace("iə", "ɪə", StringComparison.Ordinal)
            .Replace("uə", "ʊə", StringComparison.Ordinal);

        var sb = new StringBuilder(s.Length);
        for (var i = 0; i < s.Length; i++)
        {
            var ch = s[i];
            var followedByLong = i + 1 < s.Length && s[i + 1] == 'ː';
            if (!followedByLong)
            {
                ch = ch switch
                {
                    'i' => 'ɪ',
                    'u' => 'ʊ',
                    'ɔ' => 'ɒ',
                    _ => ch,
                };
            }
            sb.Append(ch);
        }
        return sb.ToString();
    }
}
