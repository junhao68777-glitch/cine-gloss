using CineGloss.Core.SeriesContext;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Reference;
using CineGloss.Core.Translation.Running;
using CineGloss.Core.Translation.Validation;

namespace CineGloss.Core.Translation.Tracing;

public enum TraceKind
{
    Batch,
    Series
}

public enum BatchOrigin
{
    FirstFromPosition,
    Forward,
    Backfill,
    SplitFrom,
    UserRetry,
    RetryFailed
}

public enum TraceOutcome
{
    Succeeded,
    RepairNext,
    RetryNext,
    Split,
    Failed,
    Cancelled
}

public enum NotSentReason
{
    NoLetters,
    AlreadyAccepted
}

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
    ContextAfter,
    Reference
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
    IReadOnlyList<TraceDroppedGloss> Dropped)
{
    public IReadOnlyList<int> Refs { get; init; } = [];
    public CueSource Source { get; init; }
}

public sealed record TraceVideo(string MediaId, string Title, int? Season, int? Episode);

public sealed record TraceConfig(
    ChatProvider Provider,
    string Host,
    string Model,
    string? ReasoningEffort,
    int PromptVersion,
    int OutputFormatVersion,
    int GlossRuleVersion)
{
    public int? ReferencePromptVersion { get; init; }
}

public sealed record TraceEstimate(
    int EstimatedInput,
    int EstimatedOutput,
    int MaxTokens,
    int CueCount,
    double OutputPerCue,
    bool OutputPerCueIsInitial,
    int ReasoningReserve,
    int MaxOutputLimit,
    bool CappedByLimit);

public sealed record TraceNotSent(int CueIndex, string Text, NotSentReason Reason);

public sealed record TraceComposition(
    int SystemChars,
    int UserChars,
    IReadOnlyList<TracePart> Parts,
    IReadOnlyList<TraceNotSent> NotSent);

public sealed record TraceResult(
    TraceOutcome Outcome,
    BatchFailureKind? FailureKind,
    ChatErrorKind? TransportError,
    bool? Parsed,
    int? ItemCount,
    int ExtraIds,
    IReadOnlyList<TraceCue> Cues);

public sealed record TraceSearch(string Query, int Results, long Ms, bool Failed);

public sealed record TraceSeries(
    string SeriesKey,
    string Title,
    int? GlossaryRevision,
    bool UsedTmdb,
    IReadOnlyList<TraceSearch> Searches,
    string? Background,
    IReadOnlyList<GlossaryEntry>? Glossary,
    string? ParseError);

public sealed record TraceReferenceLine(int Rid, string Text);

public sealed record TraceReference(string TrackLabel, long OffsetMs, string Fingerprint, IReadOnlyList<TraceReferenceLine> Lines);

public sealed record TraceRecord
{
    public required int FormatVersion { get; init; }
    public required TraceKind Kind { get; init; }
    public required TraceVideo? Video { get; init; }
    public required long? RevisionId { get; init; }
    public required string? BatchKey { get; init; }
    public required string? BatchLabel { get; init; }
    public required int? FirstCue { get; init; }
    public required int? LastCue { get; init; }
    public required BatchOrigin? Origin { get; init; }
    public required string? SplitFrom { get; init; }
    public required int Attempt { get; init; }
    public required bool IsRepair { get; init; }
    public required DateTimeOffset SentUtc { get; init; }
    public required TraceConfig Config { get; init; }
    public required TraceEstimate? Estimate { get; init; }
    public required TraceComposition? Composition { get; init; }
    public required TraceHttpRequest? Request { get; init; }
    public required TraceHttpResponse? Response { get; init; }
    public required TraceResult Result { get; init; }
    public required TraceSeries? Series { get; init; }
    public TraceReference? Reference { get; init; }
    public ReferenceSkipReason? ReferenceSkipped { get; init; }
}

public sealed record BatchTraceContext(
    TraceVideo Video,
    long RevisionId,
    string BatchKey,
    BatchOrigin Origin,
    string? SplitFrom);

public sealed record TraceBatchGroup(
    string BatchLabel,
    int FirstCue,
    int LastCue,
    IReadOnlyList<long> AttemptIds);
