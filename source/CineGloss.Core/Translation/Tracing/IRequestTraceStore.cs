namespace CineGloss.Core.Translation.Tracing;

public interface IRequestTraceStore
{
    void Save(TraceRecord record, Action<long>? onSaved = null);
    IReadOnlyList<TraceBatchGroup> RecordedBatches(long revisionId, int firstCue, int lastCue);
    long? LatestSeries(string seriesKey);
    Task<TraceRecord?> ReadAsync(long id, CancellationToken ct);
    string? FilePath(long id);
    void PruneAfterPromote(long revisionId);
    long TotalBytes();
    string RootDirectory { get; }
}
