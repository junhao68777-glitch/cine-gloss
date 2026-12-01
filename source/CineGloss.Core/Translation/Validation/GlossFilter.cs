using CineGloss.Core.Lexicon;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Tracing;

namespace CineGloss.Core.Translation.Validation;

public sealed record GlossFilterResult(
    IReadOnlyList<Gloss> Kept,
    IReadOnlyList<TraceDroppedGloss> Dropped,
    bool CapHit);

public sealed class GlossFilter(ILexicon? lexicon)
{
    public const int MaxPerCue = 8;

    public (IReadOnlyList<Gloss> Kept, bool CapHit) Filter(
        string cueText,
        IReadOnlyList<Gloss> glosses,
        IReadOnlyList<string> unlisted)
    {
        var result = FilterDetailed(cueText, glosses, unlisted);
        return (result.Kept, result.CapHit);
    }

    public GlossFilterResult FilterDetailed(
        string cueText,
        IReadOnlyList<Gloss> glosses,
        IReadOnlyList<string> unlisted)
    {
        ArgumentNullException.ThrowIfNull(glosses);
        ArgumentNullException.ThrowIfNull(unlisted);

        if (glosses.Count == 0)
            return new GlossFilterResult([], [], false);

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
        var dropped = new List<TraceDroppedGloss>();
        foreach (var gloss in glosses)
        {
            var termWords = CueText.Segment(gloss.Term)
                .Where(s => s.Kind == TextSegmentKind.Word)
                .Select(s => s.Text)
                .ToArray();
            if (termWords.Length == 0)
            {
                dropped.Add(new TraceDroppedGloss(gloss.Term, gloss.Meaning, GlossDropReason.NotInCue));
                continue;
            }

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
            {
                dropped.Add(new TraceDroppedGloss(gloss.Term, gloss.Meaning, GlossDropReason.NotInCue));
                continue;
            }

            if (termWords.Length == 1 && lexicon is not null)
            {
                var lookup = lexicon.Lookup(termWords[0]);
                if (lookup is not null && lookup.Entry.IsBasic)
                {
                    dropped.Add(new TraceDroppedGloss(gloss.Term, gloss.Meaning, GlossDropReason.BasicWord));
                    continue;
                }
            }

            valid.Add(gloss);
        }

        if (valid.Count <= MaxPerCue)
            return new GlossFilterResult(valid, dropped, false);

        var unlistedSet = new HashSet<string>(unlisted, StringComparer.OrdinalIgnoreCase);
        var keptIndices = new HashSet<int>();
        var prioritized = new List<Gloss>(MaxPerCue);
        for (var i = 0; i < valid.Count && prioritized.Count < MaxPerCue; i++)
        {
            if (unlistedSet.Contains(valid[i].Term))
            {
                prioritized.Add(valid[i]);
                keptIndices.Add(i);
            }
        }
        for (var i = 0; i < valid.Count && prioritized.Count < MaxPerCue; i++)
        {
            if (keptIndices.Contains(i))
                continue;
            prioritized.Add(valid[i]);
            keptIndices.Add(i);
        }
        for (var i = 0; i < valid.Count; i++)
        {
            if (!keptIndices.Contains(i))
                dropped.Add(new TraceDroppedGloss(valid[i].Term, valid[i].Meaning, GlossDropReason.OverCap));
        }

        return new GlossFilterResult(prioritized, dropped, true);
    }

    private string? ResolveLemma(string word)
    {
        var result = lexicon?.Lookup(word);
        if (result is null)
            return null;
        return result.Entry.Lemma ?? result.Entry.Word;
    }
}
