using CineGloss.Core.Lexicon;
using CineGloss.DictBuilder.Phonetics;
using CineGloss.DictBuilder.Sources;

namespace CineGloss.DictBuilder.Build;

internal static class DictBuild
{
    private sealed record WordCandidate(EcdictRow Row, IReadOnlyList<string> Senses, bool IsLowercase);
    private sealed record PhraseCandidate(string Phrase, IReadOnlyList<string> Senses, bool IsLowercase);

    public static DictData Build(
        IEnumerable<EcdictRow> ecdict,
        IReadOnlyDictionary<string, IReadOnlyList<string>> britfone,
        IReadOnlyDictionary<string, IReadOnlyList<string>> cmudict)
    {
        var wordCandidates = new Dictionary<string, WordCandidate>(StringComparer.Ordinal);
        var phraseCandidates = new Dictionary<string, PhraseCandidate>(StringComparer.Ordinal);

        foreach (var row in ecdict)
        {
            var senses = ParseSenses(row.Translation);
            if (senses.Count == 0)
                continue;

            var normalized = WordNormalizer.Normalize(row.Word);
            if (normalized.Length == 0)
                continue;

            var isLower = string.Equals(row.Word, normalized, StringComparison.Ordinal);

            if (normalized.Contains(' '))
            {
                if (!phraseCandidates.TryGetValue(normalized, out var existing) || (isLower && !existing.IsLowercase))
                    phraseCandidates[normalized] = new PhraseCandidate(normalized, senses, isLower);
            }
            else
            {
                if (!wordCandidates.TryGetValue(normalized, out var existing) || (isLower && !existing.IsLowercase))
                    wordCandidates[normalized] = new WordCandidate(row, senses, isLower);
            }
        }

        var preliminaryWords = new Dictionary<string, WordEntry>(wordCandidates.Count, StringComparer.Ordinal);
        var reverseBest = new Dictionary<string, (int FrqRank, string Lemma)>(StringComparer.Ordinal);

        foreach (var (word, cand) in wordCandidates)
        {
            var tags = ParseTags(cand.Row.Tag);
            var (lemma, forms) = ParseExchange(cand.Row.Exchange, word);

            preliminaryWords[word] = new WordEntry(
                word,
                cand.Row.Word,
                [],
                [],
                cand.Senses,
                tags,
                lemma);

            var frqRank = cand.Row.Frq > 0 ? cand.Row.Frq : int.MaxValue;
            foreach (var form in forms)
            {
                if (wordCandidates.ContainsKey(form))
                    continue;

                if (!reverseBest.TryGetValue(form, out var current) ||
                    frqRank < current.FrqRank ||
                    (frqRank == current.FrqRank && string.CompareOrdinal(word, current.Lemma) < 0))
                {
                    reverseBest[form] = (frqRank, word);
                }
            }
        }

        var lemmas = reverseBest
            .OrderBy(static kv => kv.Key, StringComparer.Ordinal)
            .ToDictionary(static kv => kv.Key, static kv => kv.Value.Lemma, StringComparer.Ordinal);

        var memoryStore = new MemoryLexiconStore();
        foreach (var entry in preliminaryWords.Values)
            memoryStore.AddWord(entry);
        foreach (var (form, lemma) in lemmas)
            memoryStore.AddLemma(form, lemma);

        var lexicon = new StoreLexicon(memoryStore);
        var phrases = new List<(string Key, PhraseEntry Phrase)>();
        foreach (var cand in phraseCandidates.Values)
        {
            var key = lexicon.PhraseKeyOf(cand.Phrase);
            if (key is null)
                continue;
            phrases.Add((key, new PhraseEntry(cand.Phrase, cand.Senses)));
        }
        phrases.Sort(static (a, b) =>
        {
            var cmp = string.CompareOrdinal(a.Key, b.Key);
            return cmp != 0 ? cmp : string.CompareOrdinal(a.Phrase.Phrase, b.Phrase.Phrase);
        });

        var finalWords = new List<WordEntry>(preliminaryWords.Count);
        foreach (var word in preliminaryWords.Keys.OrderBy(static k => k, StringComparer.Ordinal))
        {
            var entry = preliminaryWords[word];
            var row = wordCandidates[word].Row;

            IReadOnlyList<string> uk;
            if (britfone.TryGetValue(word, out var bf) && bf.Count > 0)
            {
                uk = bf.Count <= 2 ? bf : [bf[0], bf[1]];
            }
            else
            {
                var ecUk = EcdictPhonetic.Convert(row.Phonetic);
                uk = ecUk is not null ? [ecUk] : [];
            }

            IReadOnlyList<string> usRaw = [];
            if (cmudict.TryGetValue(word, out var cmu) && cmu.Count > 0)
            {
                usRaw = cmu;
            }
            else
            {
                foreach (var usCand in UsSpelling.Candidates(word))
                {
                    if (cmudict.TryGetValue(usCand, out var alt) && alt.Count > 0)
                    {
                        usRaw = alt;
                        break;
                    }
                }
            }

            var us = ReadingOrder.SortUs(usRaw, uk.Count > 0 ? uk[0] : null);
            finalWords.Add(entry with { PhoneticsUk = uk, PhoneticsUs = us });
        }

        return new DictData(finalWords, lemmas, phrases);
    }

    private static IReadOnlyList<string> ParseSenses(string translation)
    {
        if (string.IsNullOrWhiteSpace(translation))
            return [];

        var normalized = translation.Replace("\\n", "\n", StringComparison.Ordinal);
        var lines = normalized.Split('\n');
        var result = new List<string>(3);
        var hasChinese = false;

        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("[网络]", StringComparison.Ordinal))
                continue;
            if (ContainsChinese(line))
                hasChinese = true;
            result.Add(line);
            if (result.Count == 3)
                break;
        }

        return hasChinese ? result : [];
    }

    private static bool ContainsChinese(string text)
    {
        foreach (var ch in text)
        {
            if (ch is >= '\u4e00' and <= '\u9fff')
                return true;
        }
        return false;
    }

    private static ExamTags ParseTags(string tagField)
    {
        if (string.IsNullOrWhiteSpace(tagField))
            return ExamTags.None;

        var tags = ExamTags.None;
        foreach (var token in tagField.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            tags |= token switch
            {
                "zk" => ExamTags.Zk,
                "gk" => ExamTags.Gk,
                "cet4" => ExamTags.Cet4,
                "cet6" => ExamTags.Cet6,
                "ky" => ExamTags.Ky,
                _ => ExamTags.None,
            };
        }
        return tags;
    }

    private static (string? Lemma, List<string> Forms) ParseExchange(string exchange, string word)
    {
        string? lemma = null;
        var forms = new List<string>();
        if (string.IsNullOrWhiteSpace(exchange))
            return (lemma, forms);

        foreach (var item in exchange.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            var colon = item.IndexOf(':');
            if (colon <= 0 || colon == item.Length - 1)
                continue;

            var code = item[..colon];
            var value = WordNormalizer.Normalize(item[(colon + 1)..].Trim());
            if (value.Length == 0 || value.Contains(' '))
                continue;

            if (code == "0")
            {
                if (!string.Equals(value, word, StringComparison.Ordinal))
                    lemma = value;
            }
            else if (code is "p" or "d" or "i" or "3" or "s" or "r" or "t")
            {
                if (!string.Equals(value, word, StringComparison.Ordinal))
                    forms.Add(value);
            }
        }

        return (lemma, forms);
    }
}
