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
    IReadOnlyList<ProbeTarget> ListProbePending(int version, int limit);
    void SaveProbe(string mediaId, MediaTechInfo? tech, string? frameFile, int version);
}
