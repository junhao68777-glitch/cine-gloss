using CineGloss.Core.Lexicon;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;

namespace CineGloss.Presentation.Player.Lookup;

public sealed record CueGlossContext(
    IReadOnlyList<Gloss> Glosses,
    IReadOnlyList<TextSegment> Segments,
    ILexicon? Lexicon)
{
    public IReadOnlyList<GlossaryEntry> Glossary { get; init; } = [];
}

public static class LookupCardBuilder
{
    private const string PendingContextText = "翻译这一句后生成";
    private const string MissingUnlistedContextText = "没有生成这个词的本句释义";
    private const string BasicNote = "基础词：不生成本句释义";
    private const string UnrecordedNote = "词典未收录";

    public static LookupCard Build(
        int cueIndex,
        SentenceAnalysis analysis,
        int unitIndex,
        CueGlossContext? glossContext = null)
    {
        var unit = analysis.Units[unitIndex];
        var span = new WordSpan(cueIndex, unit.FirstWord, unit.LastWord);
        var phraseMatch = analysis.PhraseOf(unitIndex);
        MatchedGlosses? matched = glossContext is not null
            ? GlossMatcher.Match(analysis, unitIndex, glossContext.Glosses, glossContext.Segments, glossContext.Lexicon)
            : null;

        PhraseBox? phrase = phraseMatch is null
            ? null
            : new PhraseBox(
                phraseMatch.Phrase.Phrase,
                phraseMatch.Phrase.Senses.Count > 0 ? phraseMatch.Phrase.Senses[0] : "",
                glossContext is null ? PendingContextText : matched?.PhraseMeaning);

        if (unit.Lookup is not { } lookup)
        {
            ContextBox contextBox;
            if (glossContext is null)
            {
                contextBox = new ContextBox(PendingContextText, IsPending: true);
            }
            else if (!string.IsNullOrEmpty(matched?.UnitMeaning))
            {
                contextBox = new ContextBox(matched.UnitMeaning, IsPending: false);
            }
            else if (FindGlossaryTarget(glossContext.Glossary, unit.Text) is { } target)
            {
                contextBox = new ContextBox($"{target}（对照表）", IsPending: false);
            }
            else
            {
                contextBox = new ContextBox(MissingUnlistedContextText, IsPending: true);
            }

            return new LookupCard(
                Span: span,
                Headword: unit.Text,
                Phonetics: null,
                InflectionHint: null,
                Tags: [],
                Phrase: phrase,
                Context: contextBox,
                Senses: [],
                Own: null,
                Note: UnrecordedNote,
                PausesPlayback: phrase is not null || !contextBox.IsPending);
        }

        var entry = lookup.Entry;
        var phonetics = FormatPhonetics(entry.PhoneticsUk, entry.PhoneticsUs);
        var inflectionHint = lookup.InflectedFrom is not null
            ? $"{lookup.InflectedFrom} → {entry.Word}（词形还原）"
            : null;
        var tags = ExamRules.LabelsOf(entry);

        ContextBox? context;
        if (entry.IsBasic)
        {
            context = null;
        }
        else if (glossContext is null)
        {
            context = new ContextBox(PendingContextText, IsPending: true);
        }
        else if (!string.IsNullOrEmpty(matched?.UnitMeaning))
        {
            context = new ContextBox(matched.UnitMeaning, IsPending: false);
        }
        else
        {
            context = null;
        }

        var own = lookup.OwnSenses.Count > 0 ? new OwnSensesBox(lookup.Surface, lookup.OwnSenses) : null;
        var note = entry.IsBasic ? BasicNote : null;

        return new LookupCard(
            Span: span,
            Headword: entry.Headword,
            Phonetics: phonetics,
            InflectionHint: inflectionHint,
            Tags: tags,
            Phrase: phrase,
            Context: context,
            Senses: entry.Senses,
            Own: own,
            Note: note,
            PausesPlayback: true);
    }

    private static string? FindGlossaryTarget(IReadOnlyList<GlossaryEntry> glossary, string surface)
    {
        foreach (var entry in glossary)
        {
            if (string.Equals(entry.Source, surface, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(entry.Target))
            {
                return entry.Target;
            }
        }
        return null;
    }

    private static string? FormatPhonetics(IReadOnlyList<string> uk, IReadOnlyList<string> us)
    {
        var ukPart = uk.Count > 0 ? "英 " + string.Join("、", uk.Select(static p => $"/{p}/")) : null;
        var usPart = us.Count > 0 ? "美 " + string.Join("、", us.Select(static p => $"/{p}/")) : null;
        if (ukPart is not null && usPart is not null)
            return $"{ukPart}  {usPart}";
        return ukPart ?? usPart;
    }
}
