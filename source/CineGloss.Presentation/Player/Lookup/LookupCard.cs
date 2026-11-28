using CineGloss.Core.Lexicon;

namespace CineGloss.Presentation.Player.Lookup;

public readonly record struct WordRef(int CueIndex, int WordIndex);

public sealed record WordSpan(int CueIndex, int FirstWord, int LastWord);

public sealed record LineLookup(SentenceAnalysis Analysis, IReadOnlyList<ExamMark> Marks);

public sealed record PhraseBox(string Phrase, string Meaning, string? ContextText);

public sealed record ContextBox(string Text, bool IsPending);

public sealed record OwnSensesBox(string Word, IReadOnlyList<string> Senses);

public sealed record LookupCard(
    WordSpan Span,
    string Headword,
    string? Phonetics,
    string? InflectionHint,
    IReadOnlyList<ExamLabel> Tags,
    PhraseBox? Phrase,
    ContextBox? Context,
    IReadOnlyList<string> Senses,
    OwnSensesBox? Own,
    string? Note,
    bool PausesPlayback);
