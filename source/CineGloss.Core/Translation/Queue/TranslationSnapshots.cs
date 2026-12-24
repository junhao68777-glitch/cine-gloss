using CineGloss.Core.SeriesContext;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Batching;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Reference;
using CineGloss.Core.Translation.Running;

namespace CineGloss.Core.Translation.Queue;

public sealed record SeriesFacts(string? Title, string? OriginalTitle, string? Overview, IReadOnlyList<string> Characters);

public sealed record SeriesRequest(string SeriesKey, string Title, int? Year, int? Season)
{
    public string? FallbackSeriesKey { get; init; }
    public SeriesFacts? Facts { get; init; }
}

public sealed record TranslationJobRequest(
    string MediaId,
    string Title,
    string TrackId,
    IReadOnlyList<Cue> Cues,
    string SourceHash,
    int StartCueIndex,
    bool Retranslate)
{
    public string TrackLabel { get; init; } = string.Empty;
    public PreparedReference? Reference { get; init; }
    public ReferenceSkipReason? ReferenceSkip { get; init; }
    public TranslationJobKey Key => new(MediaId, TrackId);
    public SeriesRequest? Series { get; init; }
    public bool AllowSearch { get; init; }
    public int? Season { get; init; }
    public int? Episode { get; init; }
}

public enum TranslationWait
{
    None,
    Network,
    WiFi
}

public enum JobState
{
    Queued,
    PreparingContext,
    Running,
    Stopped,
    Completed,
    CompletedWithFailures,
    ConfigurationError
}

public enum BatchState
{
    Waiting,
    Requesting,
    Retrying,
    Succeeded,
    Cached,
    Failed,
    Split,
    Cancelled
}

public sealed record BatchSnapshot(
    string Label,
    int FirstCue,
    int LastCue,
    TranslationRowKind Kind,
    BatchState State,
    int Attempt,
    int Received,
    int Total,
    IReadOnlyList<BatchAttemptUsage> Usage,
    TimeSpan Elapsed,
    IReadOnlyList<BatchAttemptFailure> Failures,
    int GlossCapHits)
{
    public IReadOnlyList<long> TraceIds { get; init; } = [];
}

public enum ContextState
{
    NotNeeded,
    NotGenerated,
    Generating,
    Ready,
    FailedSkipped
}

public sealed record JobSnapshot(
    string MediaId,
    string Title,
    string SourceHash,
    JobState State,
    int DoneCues,
    int TotalCues,
    IReadOnlyList<BatchSnapshot> Rows,
    TimeSpan Elapsed,
    int InputTokens,
    int OutputTokens,
    int? ReasoningTokens,
    ChatErrorKind? ConfigurationError,
    int? ConfigurationStatus,
    ContextState Context)
{
    public string TrackId { get; init; } = string.Empty;
    public string TrackLabel { get; init; } = string.Empty;
    public TranslationJobKey Key => new(MediaId, TrackId);
    public SeriesContextRecord? ContextRecord { get; init; }
    public ChatUsage? ContextUsage { get; init; }
    public long? RevisionId { get; init; }
    public TranslationWait Wait { get; init; }
}

public enum TranslationChangeKind
{
    JobAdded,
    JobState,
    Batch,
    Results,
    JobRemoved
}

public sealed record TranslationChanged(
    string MediaId,
    TranslationChangeKind Kind,
    string? BatchLabel,
    IReadOnlyList<int>? CueIndices)
{
    public string TrackId { get; init; } = string.Empty;
}

public sealed record VideoTranslationStatus(
    Cache.VideoTranslationState State,
    int Done,
    int Total,
    bool IsActive)
{
    public bool IsQueued { get; init; }
}
