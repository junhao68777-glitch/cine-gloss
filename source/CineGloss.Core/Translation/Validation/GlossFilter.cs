using CineGloss.Core.Lexicon;
using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Translation.Validation;

public sealed class GlossFilter(ILexicon? lexicon)
{
    public const int MaxPerCue = 8;

    public (IReadOnlyList<Gloss> Kept, bool CapHit) Filter(
        string cueText,
        IReadOnlyList<Gloss> glosses,
        IReadOnlyList<string> unlisted)
    {
        ArgumentNullException.ThrowIfNull(glosses);
        ArgumentNullException.ThrowIfNull(unlisted);

        if (glosses.Count == 0)
            return ([], false);

        var sentenceWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sentenceLemmas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var seg in CueText.Segment(CueText.ForDisplay(cueText)))
        {
            if (seg.Kind != TextSegmentKind.Word)
                continue;
            sentenceWords.Add(seg.Text);
            if (lexicon is not null)
            {
                var lemma = ResolveLemma(seg.Text);
                if (lemma is not null)
                    sentenceLemmas.Add(lemma);
            }
        }

        var valid = new List<Gloss>(glosses.Count);
        foreach (var gloss in glosses)
        {
            var termWords = CueText.Segment(gloss.Term)
                .Where(s => s.Kind == TextSegmentKind.Word)
                .Select(s => s.Text)
                .ToArray();
            if (termWords.Length == 0)
                continue;

            var allFound = true;
            foreach (var word in termWords)
            {
                if (sentenceWords.Contains(word))
                    continue;
                var lemma = lexicon is not null ? ResolveLemma(word) : null;
                if (lemma is not null && (sentenceLemmas.Contains(lemma) || sentenceWords.Contains(lemma)))
                    continue;
                allFound = false;
                break;
            }
            if (!allFound)
                continue;

            if (termWords.Length == 1 && lexicon is not null)
            {
                var lookup = lexicon.Lookup(termWords[0]);
                if (lookup is not null && lookup.Entry.IsBasic)
                    continue;
            }

            valid.Add(gloss);
        }

        if (valid.Count <= MaxPerCue)
            return (valid, false);

        var unlistedSet = new HashSet<string>(unlisted, StringComparer.OrdinalIgnoreCase);
        var prioritized = new List<Gloss>(MaxPerCue);
        foreach (var g in valid)
        {
            if (unlistedSet.Contains(g.Term))
            {
                prioritized.Add(g);
                if (prioritized.Count == MaxPerCue)
                    return (prioritized, true);
            }
        }
        foreach (var g in valid)
        {
            if (unlistedSet.Contains(g.Term))
                continue;
            prioritized.Add(g);
            if (prioritized.Count == MaxPerCue)
                break;
        }

        return (prioritized, true);
    }

    private string? ResolveLemma(string word)
    {
        var result = lexicon?.Lookup(word);
        if (result is null)
            return null;
        return result.Entry.Lemma ?? result.Entry.Word;
    }
}
