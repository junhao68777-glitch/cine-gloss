using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Validation;

namespace CineGloss.Core.Translation.Tracing;

public sealed record TraceHeader(string Name, string Value);

public sealed record TraceHttpRequest(
    string Method,
    string Url,
    IReadOnlyList<TraceHeader> Headers,
    string Body);

public sealed record TraceEvent(long Ms, string Data);

public sealed record TraceHttpResponse(
    int? Status,
    IReadOnlyList<TraceHeader> ErrorHeaders,
    string? ErrorBodyPrefix,
    IReadOnlyList<TraceEvent> Events,
    long? FirstDataMs,
    string Content,
    string? FinishReason,
    ChatUsage? Usage,
    long TotalMs);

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
