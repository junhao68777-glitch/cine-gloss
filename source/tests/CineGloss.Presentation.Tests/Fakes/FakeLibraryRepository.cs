using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;

namespace CineGloss.Presentation.Tests.Fakes;

internal sealed class FakeLibraryRepository : ILibraryRepository
{
    public void SetPreferredSource(long titleId, string? source)
    {
        if (GetTitle(titleId) is { } title)
            AddTitle(title with { PreferredSource = source });
    }

    public List<LibraryRoot> Roots { get; } = [];
    public Dictionary<long, LibraryTitleDetail> Details { get; } = [];

    public void AddTitle(LibraryTitleDetail detail) => Details[detail.Summary.Id] = detail;

    public IReadOnlyList<LibraryRoot> ListRoots() => [.. Roots];
    public LibraryRoot AddRoot(string path, DateTimeOffset addedUtc) => new(Roots.Count + 1, path, 0, null);
    public void RemoveRoot(long rootId) => Roots.RemoveAll(r => r.Id == rootId);
    public IReadOnlyList<IndexedFile> ListFiles(long rootId) => [];
    public ScanApplyResult ApplyScan(long rootId, ScanChanges changes, Func<string, bool> fileExists, DateTimeOffset scannedUtc) => new(0, 0, 0, 0);

    public IReadOnlyList<LibraryTitleSummary> ListTitles(MediaKind kind) =>
        Details.Values.Where(d => d.Summary.Kind == kind).Select(d => d.Summary).ToArray();

    public LibraryTitleDetail? GetTitle(long titleId) =>
        Details.TryGetValue(titleId, out var detail) ? detail : null;

    public IReadOnlyList<ProbeTarget> ListProbePending(int version, int limit) => [];
    public void SaveProbe(string mediaId, MediaTechInfo? tech, string? frameFile, int version) { }
    public IReadOnlyList<MetadataTarget> ListMetadataPending(bool includeFailed) => [];
    public void SaveMetadata(long titleId, MediaMetadata metadata, IReadOnlyList<EpisodeName> episodes,
        MetadataImages images, bool isManual, DateTimeOffset utc) { }
    public void SetMetadataState(long titleId, MetadataState state, DateTimeOffset utc) { }

    public IReadOnlyList<LibraryTitleSummary> Search(string text, int limit) =>
        Details.Values
            .Select(d => d.Summary)
            .Where(s => s.Title.Contains(text, StringComparison.OrdinalIgnoreCase))
            .Take(limit)
            .ToArray();
}
