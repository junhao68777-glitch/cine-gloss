using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Batching;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Reference;
using CineGloss.Core.Translation.Tracing;
using CineGloss.Core.Translation.Validation;

namespace CineGloss.Core.Translation.Running;

public sealed record BatchWork(
    TranslationRow Row,
    IReadOnlyList<Cue> Cues,
    IReadOnlyList<TranslationItem> Items,
    SeriesGlossary? Glossary,
    ModelProfile Profile,
    BatchLimits Limits,
    string ProfileFingerprint)
{
    public BatchTraceContext? Trace { get; init; }
    public PreparedReference? Reference { get; init; }
    public ReferenceSkipReason? ReferenceSkip { get; init; }
}

public enum BatchFailureKind
{
    Transport,
    Truncated,
    TruncatedSingle,
    Unparsable,
    Empty,
    Validation,
    ContentFilter,
    ToolCalls,
    UnknownFinish,
    RetryAfterTooLong
}

public sealed record BatchAttemptFailure(
    int Attempt,
    BatchFailureKind Kind,
    ChatErrorKind? Transport,
    int? StatusCode,
    IReadOnlyList<CueFailure> Cues,
    int Expected,
    int Accepted,
    string? RawFinishReason,
    int? WaitSeconds);

public sealed record BatchAttemptUsage(
    int Attempt,
    bool IsRepair,
    int EstimatedInput,
    int EstimatedOutput,
    ChatUsage? Usage,
    TimeSpan Elapsed);

public abstract record BatchOutcome
{
    public sealed record Succeeded : BatchOutcome;
    public sealed record Failed(bool IsConfigurationError) : BatchOutcome;
    public sealed record Split(TranslationRow A, TranslationRow B) : BatchOutcome;
    public sealed record Interrupted : BatchOutcome;
}

public interface IBatchObserver
{
    void Attempting(int attempt, bool isRetry);
    void Received(int itemCount);
    void Accepted(IReadOnlyList<CueResult> results);
    void Usage(BatchAttemptUsage usage);
    void AttemptFailed(BatchAttemptFailure failure);
    void TraceSaved(long traceId);
}
