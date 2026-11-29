namespace CineGloss.Core.Library;

public interface IMetadataService
{
    bool IsConfigured { get; }
    Task<IReadOnlyList<MetadataCandidate>> SearchCandidatesAsync(MediaKind kind, string query, CancellationToken ct);
    Task RematchAsync(long titleId, MetadataCandidate candidate, CancellationToken ct);
    void KeyChanged();
    Task<string> TestConnectionAsync(CancellationToken ct);
}
