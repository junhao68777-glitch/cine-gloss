using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Infrastructure.Library;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Library;

public sealed class LocalFoldersTests : IDisposable
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
    private readonly string directory = TestPaths.NewTempDirectory();
    private readonly SqliteDatabase database;
    private readonly SqliteLibraryRepository repository;
    private readonly SqliteLocalGrantStore grants;
    private readonly FakeLocalFiles files = new();
    private readonly StubLibraryService library;
    private readonly LocalFolders folders;

    public LocalFoldersTests()
    {
        database = new SqliteDatabase(Path.Combine(directory, "folders.db"));
        repository = new SqliteLibraryRepository(database);
        grants = new SqliteLocalGrantStore(database);
        library = new StubLibraryService(repository, BaseTime);
        folders = new LocalFolders(library, repository, grants, files, new FixedClock(BaseTime));
    }

    [Fact]
    public void Readding_a_folder_reuses_its_number()
    {
        const string key = "com.android.externalstorage.documents|primary:Movies";
        var first = folders.Add("content://tree/1", key, "Movies");
        Assert.Equal(AddFolderOutcome.Added, first);
        var root1 = Assert.Single(repository.ListRoots());

        var releasedUri = folders.Remove(root1.Id);
        Assert.Equal("content://tree/1", releasedUri);
        Assert.Empty(repository.ListRoots());

        var second = folders.Add("content://tree/2", key, "Movies");
        Assert.Equal(AddFolderOutcome.Restored, second);
        var root2 = Assert.Single(repository.ListRoots());
        Assert.Equal(root1.Path, root2.Path);
        Assert.Single(grants.List());
    }

    [Fact]
    public void Folder_inside_an_added_one_is_not_added_twice()
    {
        const string parentKey = "com.android.externalstorage.documents|primary:Movies";
        Assert.Equal(AddFolderOutcome.Added, folders.Add("content://tree/movies", parentKey, "Movies"));
        var parentRoot = Assert.Single(repository.ListRoots());
        files.AccessibleRoots.Add(parentRoot.Path);

        var childOutcome = folders.Add("content://tree/sub", parentKey + "/Drama", "Drama");
        Assert.Equal(AddFolderOutcome.AlreadyAdded, childOutcome);
        Assert.Single(repository.ListRoots());
    }

    [Fact]
    public void Folder_inside_an_unreachable_one_is_added()
    {
        const string parentKey = "com.android.externalstorage.documents|primary:Movies";
        Assert.Equal(AddFolderOutcome.Added, folders.Add("content://tree/movies", parentKey, "Movies"));
        // Parent is NOT in AccessibleRoots -> unreachable.

        var childOutcome = folders.Add("content://tree/sub", parentKey + "/Drama", "Drama");
        Assert.Equal(AddFolderOutcome.Added, childOutcome);
        Assert.Equal(2, repository.ListRoots().Count);
    }

    [Fact]
    public void Repick_keeps_every_address()
    {
        const string key1 = "com.android.externalstorage.documents|primary:Movies";
        const string key2 = "com.android.externalstorage.documents|primary:MoviesRenamed";
        folders.Add("content://tree/1", key1, "Movies");
        var rootBefore = Assert.Single(repository.ListRoots());
        Assert.True(LocalFilePath.TryParse(rootBefore.Path, out var grantId, out _));

        var ok = folders.Repick(grantId, "content://tree/2", key2, "MoviesRenamed");
        Assert.True(ok);
        var rootAfter = Assert.Single(repository.ListRoots());
        Assert.Equal(rootBefore.Path, rootAfter.Path);
        Assert.Equal("MoviesRenamed", grants.Find(grantId)!.DisplayName);
        Assert.Equal("content://tree/2", grants.Find(grantId)!.SystemUri);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    private sealed class FakeLocalFiles : ILocalFileAccess
    {
        public HashSet<string> AccessibleRoots { get; } = new(StringComparer.OrdinalIgnoreCase);
        public IReadOnlyList<MediaFileInfo>? ListVideos(string rootPath, IProgress<int>? checkedFiles, CancellationToken ct) => [];
        public bool Exists(string path) => AccessibleRoots.Contains(path);
        public MediaFileInfo? Find(string path) => null;
        public Stream OpenRead(string path) => throw new NotSupportedException();
        public IReadOnlyList<LocalSiblingFile> ListSubtitles(string videoPath) => [];
    }

    private sealed class StubLibraryService(ILibraryRepository repo, DateTimeOffset now) : ILibraryService
    {
        public IReadOnlyList<LibraryRoot> Roots => repo.ListRoots();
        public bool IsScanning => false;
        public LibraryScanStatus ScanStatus => LibraryScanStatus.Idle;
        public event EventHandler? ScanStatusChanged { add { } remove { } }
        public void Start() { }
        public LibraryRoot AddFolder(string path) => repo.AddRoot(path, now);
        public void RemoveFolder(long rootId) => repo.RemoveRoot(rootId);
        public void RescanAll() { }
        public void SyncServers(IReadOnlyCollection<long>? serverRowIds = null) { }
        public Task WhenIdleAsync() => Task.CompletedTask;
    }

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }
}
