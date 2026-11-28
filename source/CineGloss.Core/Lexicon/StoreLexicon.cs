using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Lexicon;

public sealed class StoreLexicon(ILexiconStore store) : ILexicon
{
    private static readonly string[] ContractionSuffixes = ["'s", "'re", "'ll", "'ve", "'m", "'d", "n't"];

    public LookupResult? Lookup(string surfaceWord)
    {
        if (string.IsNullOrWhiteSpace(surfaceWord))
            return null;

        var normalized = WordNormalizer.Normalize(surfaceWord);
        var direct = LookupCore(normalized, normalized);
        if (direct is not null)
            return direct;

        foreach (var suffix in ContractionSuffixes)
        {
            if (normalized.Length > suffix.Length && normalized.EndsWith(suffix, StringComparison.Ordinal))
            {
                var stem = normalized[..^suffix.Length];
                var stripped = LookupCore(stem, normalized);
                if (stripped is not null)
                    return stripped;
            }
        }

        return null;
    }

    public bool IsBasicWord(string lemma)
    {
        if (string.IsNullOrWhiteSpace(lemma))
            return false;
        return store.FindWord(WordNormalizer.Normalize(lemma))?.IsBasic == true;
    }

    public SentenceAnalysis Analyze(IReadOnlyList<TextSegment> segments)
    {
        if (segments.Count == 0)
            return SentenceAnalysis.Empty;

        var wordSegments = new List<(int WordIndex, int SegmentIndex, string Text)>();
        var nextWordIndex = 0;
        for (var i = 0; i < segments.Count; i++)
        {
            if (segments[i].Kind == TextSegmentKind.Word)
                wordSegments.Add((nextWordIndex++, i, segments[i].Text));
        }

        if (wordSegments.Count == 0)
            return SentenceAnalysis.Empty;

        var units = new List<LexicalUnit>(wordSegments.Count);
        var unitSegRanges = new List<(int FirstSeg, int LastSeg)>(wordSegments.Count);

        var iWord = 0;
        while (iWord < wordSegments.Count)
        {
            var groupEnd = iWord;
            while (groupEnd + 1 < wordSegments.Count &&
                   IsHyphenSeparator(segments, wordSegments[groupEnd].SegmentIndex, wordSegments[groupEnd + 1].SegmentIndex))
            {
                groupEnd++;
            }

            if (groupEnd > iWord)
            {
                var compoundText = string.Join('-', wordSegments.Skip(iWord).Take(groupEnd - iWord + 1).Select(w => w.Text));
                var compoundLookup = Lookup(compoundText);
                if (compoundLookup is not null)
                {
                    units.Add(new LexicalUnit(
                        wordSegments[iWord].WordIndex,
                        wordSegments[groupEnd].WordIndex,
                        compoundText,
                        compoundLookup.Entry.Word,
                        compoundLookup));
                    unitSegRanges.Add((wordSegments[iWord].SegmentIndex, wordSegments[groupEnd].SegmentIndex));
                    iWord = groupEnd + 1;
                    continue;
                }
            }

            for (var k = iWord; k <= groupEnd; k++)
            {
                var ws = wordSegments[k];
                var lookup = Lookup(ws.Text);
                var key = lookup?.Entry.Word ?? WordNormalizer.Normalize(ws.Text);
                units.Add(new LexicalUnit(ws.WordIndex, ws.WordIndex, ws.Text, key, lookup));
                unitSegRanges.Add((ws.SegmentIndex, ws.SegmentIndex));
            }
            iWord = groupEnd + 1;
        }

        var connectedToNext = new bool[Math.Max(0, units.Count - 1)];
        for (var i = 0; i < units.Count - 1; i++)
        {
            connectedToNext[i] = AreWhitespaceSeparated(segments, unitSegRanges[i].LastSeg, unitSegRanges[i + 1].FirstSeg);
        }

        var phrases = new List<PhraseMatch>();
        for (var start = 0; start < units.Count; start++)
        {
            var maxLen = Math.Min(5, units.Count - start);
            for (var len = maxLen; len >= 2; len--)
            {
                if (!AllConnected(connectedToNext, start, len))
                    continue;

                var key = BuildJoined(units, start, len, static u => u.Key);
                var candidates = store.FindPhrases(key);
                if (candidates.Count == 0)
                    continue;

                var surfacePhrase = BuildJoined(units, start, len, static u => WordNormalizer.Normalize(u.Text));
                PhraseEntry? chosen = null;
                foreach (var candidate in candidates)
                {
                    if (string.Equals(candidate.Phrase, surfacePhrase, StringComparison.Ordinal))
                    {
                        chosen = candidate;
                        break;
                    }
                }
                chosen ??= candidates[0];
                phrases.Add(new PhraseMatch(start, start + len - 1, chosen));
                break;
            }
        }

        return new SentenceAnalysis(units, phrases);
    }

    public string? PhraseKeyOf(string phraseText)
    {
        if (string.IsNullOrWhiteSpace(phraseText))
            return null;

        foreach (var ch in phraseText)
        {
            if (ch is not ((>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or ' ' or '\'' or '’' or '-'))
                return null;
        }

        var analysis = Analyze(CueText.Segment(phraseText));
        if (analysis.Units.Count is < 2 or > 5)
            return null;

        return string.Join(' ', analysis.Units.Select(static u => u.Key));
    }

    private LookupResult? LookupCore(string candidate, string originalSurface)
    {
        var entry = store.FindWord(candidate);
        if (entry is not null)
        {
            if (!string.IsNullOrEmpty(entry.Lemma) &&
                !string.Equals(entry.Lemma, candidate, StringComparison.Ordinal))
            {
                var lemmaEntry = store.FindWord(entry.Lemma);
                if (lemmaEntry is not null)
                {
                    var own = string.Equals(candidate, originalSurface, StringComparison.Ordinal)
                        ? SenseRules.Own(entry, lemmaEntry.Word)
                        : [];
                    return new LookupResult(lemmaEntry, originalSurface, originalSurface, own);
                }
            }

            var inflectedFrom = string.Equals(candidate, originalSurface, StringComparison.Ordinal)
                ? null
                : originalSurface;
            return new LookupResult(entry, originalSurface, inflectedFrom, []);
        }

        var reverseLemma = store.FindLemma(candidate);
        if (!string.IsNullOrEmpty(reverseLemma))
        {
            var lemmaEntry = store.FindWord(reverseLemma);
            if (lemmaEntry is not null)
                return new LookupResult(lemmaEntry, originalSurface, originalSurface, []);
        }

        foreach (var guess in InflectionRules.Candidates(candidate))
        {
            var lemmaEntry = store.FindWord(guess);
            if (lemmaEntry is not null)
                return new LookupResult(lemmaEntry, originalSurface, originalSurface, []);
        }

        return null;
    }

    private static bool IsHyphenSeparator(IReadOnlyList<TextSegment> segments, int leftSeg, int rightSeg) =>
        rightSeg == leftSeg + 2 &&
        segments[leftSeg + 1].Kind == TextSegmentKind.Other &&
        segments[leftSeg + 1].Text == "-";

    private static bool AreWhitespaceSeparated(IReadOnlyList<TextSegment> segments, int leftSeg, int rightSeg)
    {
        for (var i = leftSeg + 1; i < rightSeg; i++)
        {
            var seg = segments[i];
            if (seg.Kind == TextSegmentKind.LineBreak)
                continue;
            if (seg.Kind == TextSegmentKind.Other && string.IsNullOrWhiteSpace(seg.Text))
                continue;
            return false;
        }
        return true;
    }

    private static bool AllConnected(bool[] connectedToNext, int start, int length)
    {
        for (var i = start; i < start + length - 1; i++)
        {
            if (!connectedToNext[i])
                return false;
        }
        return true;
    }

    private static string BuildJoined(
        IReadOnlyList<LexicalUnit> units, int start, int length, Func<LexicalUnit, string> selector)
    {
        var parts = new string[length];
        for (var i = 0; i < length; i++)
            parts[i] = selector(units[start + i]);
        return string.Join(' ', parts);
    }
}
