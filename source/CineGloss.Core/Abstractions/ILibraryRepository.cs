using CineGloss.Core.Library;

namespace CineGloss.Core.Abstractions;

public interface ILibraryRepository
{
    IReadOnlyList<LibraryRoot> ListRoots();
    LibraryRoot AddRoot(string path, DateTimeOffset addedUtc);
    void RemoveRoot(long rootId);
    IReadOnlyList<IndexedFile> ListFiles(long rootId);
    ScanApplyResult ApplyScan(long rootId, ScanChanges changes, Func<string, bool> fileExists, DateTimeOffset scannedUtc);
    IReadOnlyList<LibraryTitleSummary> ListTitles(MediaKind kind);
    LibraryTitleDetail? GetTitle(long titleId);
    void SetPreferredSource(long titleId, string? source);
    IReadOnlyList<ProbeTarget> ListProbePending(int version, int limit);
    void SaveProbe(string mediaId, MediaTechInfo? tech, string? frameFile, int version);
    IReadOnlyList<MetadataTarget> ListMetadataPending(bool includeFailed);
    void SaveMetadata(long titleId, MediaMetadata metadata, IReadOnlyList<EpisodeName> episodes,
        MetadataImages images, bool isManual, DateTimeOffset utc);
    void SetMetadataState(long titleId, MetadataState state, DateTimeOffset utc);
    IReadOnlyList<LibraryTitleSummary> Search(string text, int limit);
}
