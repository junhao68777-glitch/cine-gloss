namespace CineGloss.DictBuilder.Phonetics;

internal static class ArpabetToIpa
{
    public static string Convert(string arpabet)
    {
        if (string.IsNullOrWhiteSpace(arpabet))
            return "";

        var tokens = arpabet.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var phones = new List<Phone>(tokens.Length + 2);

        for (var i = 0; i < tokens.Length; i++)
        {
            var token = tokens[i];
            var stress = 0;
            var baseToken = token;
            if (token.Length > 1 && token[^1] is '0' or '1' or '2')
            {
                stress = token[^1] - '0';
                baseToken = token[..^1];
            }

            if (baseToken == "ER" && stress == 0 && i + 1 < tokens.Length && IsStressedVowel(tokens[i + 1]))
            {
                phones.Add(new Phone("ə", true, 0));
                phones.Add(new Phone("r", false, 0));
                continue;
            }

            if (TryMapVowel(baseToken, stress, out var vowelSymbol))
            {
                phones.Add(new Phone(vowelSymbol, true, stress));
                continue;
            }

            if (TryMapConsonant(baseToken, out var consonantSymbol))
                phones.Add(new Phone(consonantSymbol, false, 0));
        }

        // CMUdict often marks initial unstressed prefixes (in-/im-/e-) as IH2 before another stressed syllable.
        var firstVowelIdx = phones.FindIndex(static p => p.IsVowel);
        if (firstVowelIdx >= 0 && phones[firstVowelIdx] is { Symbol: "ɪ", Stress: 2 })
        {
            var nextVowelIdx = phones.FindIndex(firstVowelIdx + 1, static p => p.IsVowel);
            if (nextVowelIdx >= 0 && phones[nextVowelIdx].Stress is 1 or 2)
                phones[firstVowelIdx] = phones[firstVowelIdx] with { Stress = 0 };
        }

        return Syllabifier.Render(phones);
    }

    private static bool IsStressedVowel(string token) =>
        token.Length > 1 && token[^1] is '1' or '2';

    private static bool TryMapVowel(string code, int stress, out string symbol)
    {
        symbol = code switch
        {
            "AA" => "ɑː",
            "AE" => "æ",
            "AH" => stress == 0 ? "ə" : "ʌ",
            "AO" => "ɔː",
            "AW" => "aʊ",
            "AY" => "aɪ",
            "EH" => "e",
            "ER" => stress == 0 ? "ər" : "ɜːr",
            "EY" => "eɪ",
            "IH" => "ɪ",
            "IY" => stress == 0 ? "i" : "iː",
            "OW" => "oʊ",
            "OY" => "ɔɪ",
            "UH" => "ʊ",
            "UW" => stress == 0 ? "u" : "uː",
            _ => "",
        };
        return symbol.Length > 0;
    }

    private static bool TryMapConsonant(string code, out string symbol)
    {
        symbol = code switch
        {
            "CH" => "tʃ",
            "JH" => "dʒ",
            "DH" => "ð",
            "TH" => "θ",
            "SH" => "ʃ",
            "ZH" => "ʒ",
            "NG" => "ŋ",
            "HH" => "h",
            "Y" => "j",
            "R" => "r",
            "G" => "ɡ",
            "B" => "b",
            "D" => "d",
            "F" => "f",
            "K" => "k",
            "L" => "l",
            "M" => "m",
            "N" => "n",
            "P" => "p",
            "S" => "s",
            "T" => "t",
            "V" => "v",
            "W" => "w",
            "Z" => "z",
            _ => "",
        };
        return symbol.Length > 0;
    }
}
