using CineGloss.Core.Translation.Validation;

namespace CineGloss.Core.Translation.Tracing;

public enum TracePartName
{
    SeriesBackground,
    Glossary,
    ContextBefore,
    Items,
    ContextAfter
}

public sealed record TracePart(TracePartName Name, int Start, int Length, int Count);

public enum CueOutcome
{
    Accepted,
    Repaired,
    Invalid,
    Missing
}

public enum GlossDropReason
{
    NotInCue,
    BasicWord,
    OverCap
}

public sealed record TraceGloss(string Term, string Meaning);

public sealed record TraceDroppedGloss(string Term, string Meaning, GlossDropReason Reason);

public sealed record TraceCue(
    int CueIndex,
    CueOutcome Outcome,
    CueFailureReason? FailureReason,
    string? Translation,
    string? RepairedTranslation,
    int SourceLines,
    int? TranslationLines,
    IReadOnlyList<TraceGloss> Kept,
    IReadOnlyList<TraceDroppedGloss> Dropped);
