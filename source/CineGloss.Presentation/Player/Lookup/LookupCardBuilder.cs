using CineGloss.Core.Lexicon;

namespace CineGloss.Presentation.Player.Lookup;

public static class LookupCardBuilder
{
    private const string PendingContextText = "翻译这一句后生成";
    private const string BasicNote = "基础词：不生成本句释义";
    private const string UnrecordedNote = "词典未收录";

    public static LookupCard Build(int cueIndex, SentenceAnalysis analysis, int unitIndex)
    {
        var unit = analysis.Units[unitIndex];
        var span = new WordSpan(cueIndex, unit.FirstWord, unit.LastWord);
        var phraseMatch = analysis.PhraseOf(unitIndex);
        PhraseBox? phrase = phraseMatch is null
            ? null
            : new PhraseBox(
                phraseMatch.Phrase.Phrase,
                phraseMatch.Phrase.Senses.Count > 0 ? phraseMatch.Phrase.Senses[0] : "",
                PendingContextText);

        if (unit.Lookup is not { } lookup)
        {
            return new LookupCard(
                Span: span,
                Headword: unit.Text,
                Phonetics: null,
                InflectionHint: null,
                Tags: [],
                Phrase: phrase,
                Context: new ContextBox(PendingContextText, IsPending: true),
                Senses: [],
                Own: null,
                Note: UnrecordedNote,
                PausesPlayback: phrase is not null);
        }

        var entry = lookup.Entry;
        var phonetics = FormatPhonetics(entry.PhoneticsUk, entry.PhoneticsUs);
        var inflectionHint = lookup.InflectedFrom is not null
            ? $"{lookup.InflectedFrom} → {entry.Word}（词形还原）"
            : null;
        var tags = ExamRules.LabelsOf(entry);
        var context = entry.IsBasic ? null : new ContextBox(PendingContextText, IsPending: true);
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

    private static string? FormatPhonetics(IReadOnlyList<string> uk, IReadOnlyList<string> us)
    {
        var ukPart = uk.Count > 0 ? "英 " + string.Join("、", uk.Select(static p => $"/{p}/")) : null;
        var usPart = us.Count > 0 ? "美 " + string.Join("、", us.Select(static p => $"/{p}/")) : null;
        if (ukPart is not null && usPart is not null)
            return $"{ukPart}  {usPart}";
        return ukPart ?? usPart;
    }
}
