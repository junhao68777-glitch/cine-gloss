using CineGloss.Core.Lexicon;
using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Translation;

public sealed record MatchedGlosses(string? PhraseMeaning, string? UnitMeaning);

public static class GlossMatcher
{
    public static MatchedGlosses Match(
        SentenceAnalysis analysis,
        int unitIndex,
        IReadOnlyList<Gloss> glosses,
        IReadOnlyList<TextSegment> segments,
        ILexicon? lexicon)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(glosses);
        ArgumentNullException.ThrowIfNull(segments);

        if (glosses.Count == 0 || unitIndex < 0 || unitIndex >= analysis.Units.Count)
            return new MatchedGlosses(null, null);

        var unit = analysis.Units[unitIndex];
        var phrase = analysis.PhraseOf(unitIndex);
        var sentenceWords = ExtractLowerWords(segments);
        var parsed = new List<(Gloss Gloss, string[] Words)>(glosses.Count);
        foreach (var g in glosses)
        {
            var words = ExtractLowerWords(CueText.Segment(g.Term));
            if (words.Length > 0)
                parsed.Add((g, words));
        }

        Gloss? matchedPhraseGloss = null;
        if (phrase is not null)
        {
            var firstWord = analysis.Units[phrase.FirstUnit].FirstWord;
            var lastWord = analysis.Units[phrase.LastUnit].LastWord;
            var surfaceSeq = Slice(sentenceWords, firstWord, lastWord);
            var phraseSeq = ExtractLowerWords(CueText.Segment(phrase.Phrase.Phrase));
            foreach (var (g, words) in parsed)
            {
                if (words.Length < 2)
                    continue;
                if (SequenceEquals(words, surfaceSeq) ||
                    SequenceEquals(words, phraseSeq) ||
                    SequenceMatchesByLemma(words, phraseSeq, lexicon))
                {
                    matchedPhraseGloss = g;
                    break;
                }
            }
        }

        string? unitMeaning = null;

        // 1. Single-word gloss matching this unit
        var unitSurface = unit.Text.ToLowerInvariant();
        var unitLemma = unit.Lookup?.Entry.Word.ToLowerInvariant();
        foreach (var (g, words) in parsed)
        {
            if (words.Length != 1)
                continue;
            var termWord = words[0];
            if (string.Equals(termWord, unitSurface, StringComparison.Ordinal) ||
                (unitLemma is not null && string.Equals(termWord, unitLemma, StringComparison.Ordinal)))
            {
                unitMeaning = g.Meaning;
                break;
            }
            if (unitLemma is not null && lexicon is not null)
            {
                var termLemma = lexicon.Lookup(termWord)?.Entry.Word;
                if (termLemma is not null && string.Equals(termLemma, unitLemma, StringComparison.OrdinalIgnoreCase))
                {
                    unitMeaning = g.Meaning;
                    break;
                }
            }
        }

        // 2. Fallback to multi-word gloss covering this unit (if not already used by phrase box)
        if (unitMeaning is null)
        {
            foreach (var (g, words) in parsed)
            {
                if (words.Length < 2 || ReferenceEquals(g, matchedPhraseGloss))
                    continue;
                if (CoversUnit(sentenceWords, words, unit.FirstWord, unit.LastWord))
                {
                    unitMeaning = $"{g.Term}：{g.Meaning}";
                    break;
                }
            }
        }

        return new MatchedGlosses(matchedPhraseGloss?.Meaning, unitMeaning);
    }

    private static string[] ExtractLowerWords(IReadOnlyList<TextSegment> segments)
    {
        var list = new List<string>();
        foreach (var seg in segments)
        {
            if (seg.Kind == TextSegmentKind.Word)
                list.Add(seg.Text.ToLowerInvariant());
        }
        return [.. list];
    }

    private static string[] Slice(string[] words, int first, int last)
    {
        if (first < 0 || last < first || last >= words.Length)
            return [];
        var len = last - first + 1;
        var result = new string[len];
        Array.Copy(words, first, result, 0, len);
        return result;
    }

    private static bool SequenceEquals(string[] a, string[] b)
    {
        if (a.Length == 0 || a.Length != b.Length)
            return false;
        for (var i = 0; i < a.Length; i++)
        {
            if (!string.Equals(a[i], b[i], StringComparison.Ordinal))
                return false;
        }
        return true;
    }

    private static bool SequenceMatchesByLemma(string[] termWords, string[] phraseWords, ILexicon? lexicon)
    {
        if (lexicon is null || termWords.Length == 0 || termWords.Length != phraseWords.Length)
            return false;
        for (var i = 0; i < termWords.Length; i++)
        {
            if (string.Equals(termWords[i], phraseWords[i], StringComparison.Ordinal))
                continue;
            var a = lexicon.Lookup(termWords[i])?.Entry.Word;
            var b = lexicon.Lookup(phraseWords[i])?.Entry.Word ?? phraseWords[i];
            if (a is null || !string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
                return false;
        }
        return true;
    }

    private static bool CoversUnit(string[] sentenceWords, string[] termWords, int unitFirst, int unitLast)
    {
        if (termWords.Length == 0 || termWords.Length > sentenceWords.Length)
            return false;
        for (var start = 0; start <= sentenceWords.Length - termWords.Length; start++)
        {
            var end = start + termWords.Length - 1;
            if (end < unitFirst || start > unitLast)
                continue;
            var match = true;
            for (var j = 0; j < termWords.Length; j++)
            {
                if (!string.Equals(sentenceWords[start + j], termWords[j], StringComparison.Ordinal))
                {
                    match = false;
                    break;
                }
            }
            if (match)
                return true;
        }
        return false;
    }
}
