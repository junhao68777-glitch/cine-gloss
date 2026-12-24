using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Presentation.Settings;
using CineGloss.Presentation.Shell;
using CineGloss.Presentation.Tests.Fakes;
using Xunit;

namespace CineGloss.Presentation.Tests.Settings;

public sealed class LocalFolderListViewModelTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Lists_local_folders_and_marks_unavailable()
    {
        var g1 = new LocalGrant(1, LocalGrantKind.Folder, "content://1", "auth|primary:Movies", "Movies", BaseTime);
        var g2 = new LocalGrant(2, LocalGrantKind.Folder, "content://2", "auth|primary:Drama", "剧集", BaseTime);
        var grants = new MemoryGrantStore([g1, g2]);
        var roots = new[]
        {
            new LibraryRoot(10, LocalFilePath.ForFolder(1, "Movies"), 4, BaseTime),
            new LibraryRoot(11, LocalFilePath.ForFolder(2, "剧集"), 24, BaseTime)
        };
        var library = new StubLibrary(roots);
        using var vm = new LocalFolderListViewModel(library, grants, new LibraryChanges(), new ImmediateDispatcher(),
            id => id == 1, TimeZoneInfo.Utc);

        Assert.Collection(vm.Rows,
            first =>
            {
                Assert.Equal("Movies", first.Name);
                Assert.False(first.IsUnavailable);
                Assert.Contains("4 部", first.Detail);
            },
            second =>
            {
                Assert.Equal("剧集", second.Name);
                Assert.True(second.IsUnavailable);
                Assert.Contains("无法访问", second.Detail);
            });
    }

    [Fact]
    public void ScanIndicator_shows_folder_name_for_local_roots_and_full_path_for_windows()
    {
        var library = new StubLibrary([])
        {
            ScanStatus = LibraryScanStatus.Idle with
            {
                IsScanning = true,
                Roots =
                [
                    new RootScanState(1, "cinegloss-local://3/Movies", RootScanPhase.Scanning, 10),
                    new RootScanState(2, @"D:\Videos\Movies", RootScanPhase.Waiting, 0)
                ]
            }
        };
        using var indicator = new ScanIndicatorViewModel(library, new ImmediateDispatcher(), new ManualTimerFactory());

        Assert.Collection(indicator.Sources,
            local => Assert.Equal("Movies", local.Label),
            win => Assert.Equal(@"D:\Videos\Movies", win.Label));
    }

    private sealed class MemoryGrantStore(IReadOnlyList<LocalGrant> initial) : ILocalGrantStore
    {
        private readonly List<LocalGrant> list = [.. initial];
        public IReadOnlyList<LocalGrant> List() => list;
        public LocalGrant? Find(long id) => list.FirstOrDefault(g => g.Id == id);
        public LocalGrant? FindByDocument(LocalGrantKind kind, string documentKey) => null;
        public LocalGrant Add(LocalGrantKind kind, string? systemUri, string? documentKey, string displayName, DateTimeOffset utc) => throw new NotSupportedException();
        public void Update(long id, string? systemUri, string? documentKey, string displayName) { }
        public void Delete(long id) { }
        public IReadOnlyList<LocalGrant> DeleteUnusedFileGrants() => [];
    }

    private sealed class StubLibrary(IReadOnlyList<LibraryRoot> roots) : ILibraryService
    {
        public IReadOnlyList<LibraryRoot> Roots => roots;
        public bool IsScanning => ScanStatus.IsScanning;
        public LibraryScanStatus ScanStatus { get; set; } = LibraryScanStatus.Idle;
        public event EventHandler? ScanStatusChanged { add { } remove { } }
        public void Start() { }
        public LibraryRoot AddFolder(string path) => throw new NotSupportedException();
        public void RemoveFolder(long rootId) { }
        public void RescanAll() { }
        public void SyncServers(IReadOnlyCollection<long>? serverRowIds = null) { }
        public Task WhenIdleAsync() => Task.CompletedTask;
    }
}
