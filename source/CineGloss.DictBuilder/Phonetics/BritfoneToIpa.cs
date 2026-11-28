namespace CineGloss.DictBuilder.Phonetics;

internal static class BritfoneToIpa
{
    public static string Convert(string phonemes)
    {
        if (string.IsNullOrWhiteSpace(phonemes))
            return "";

        var tokens = phonemes.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var phones = new List<Phone>(tokens.Length);

        foreach (var raw in tokens)
        {
            var stress = 0;
            var token = raw;
            if (token.StartsWith('ˈ'))
            {
                stress = 1;
                token = token[1..];
            }
            else if (token.StartsWith('ˌ'))
            {
                stress = 2;
                token = token[1..];
            }

            token = token
                .Replace("ɹ", "r", StringComparison.Ordinal)
                .Replace("ɛə", "eə", StringComparison.Ordinal)
                .Replace("ɛ", "e", StringComparison.Ordinal)
                .Replace("ɐ", "ʌ", StringComparison.Ordinal)
                .Replace("g", "ɡ", StringComparison.Ordinal);

            if (token.Length == 0)
                continue;

            phones.Add(new Phone(token, IsVowel(token), stress));
        }

        return Syllabifier.Render(phones);
    }

    private static bool IsVowel(string symbol)
    {
        foreach (var ch in symbol)
        {
            if (ch is 'a' or 'e' or 'i' or 'o' or 'u' or 'æ' or 'ɑ' or 'ɒ' or 'ɔ' or 'ə' or 'ɜ' or 'ɪ' or 'ʊ' or 'ʌ')
                return true;
        }
        return false;
    }
}
