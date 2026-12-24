using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Library;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Library;

public sealed class LocalFileOpenerTests : IDisposable
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
    private readonly string directory = TestPaths.NewTempDirectory();
    private readonly SqliteDatabase database;
    private readonly SqliteMediaItemRepository items;
    private readonly SqliteLocalGrantStore grants;
    private readonly FakeLocalFiles files = new();
    private readonly LocalFileOpener opener;

    public LocalFileOpenerTests()
    {
        database = new SqliteDatabase(Path.Combine(directory, "opener.db"));
        items = new SqliteMediaItemRepository(database);
        grants = new SqliteLocalGrantStore(database);
        opener = new LocalFileOpener(items, grants, files, new FixedClock(BaseTime));
    }

    [Fact]
    public void File_inside_a_folder_uses_the_folder_record()
    {
        const string folderKey = "com.android.externalstorage.documents|primary:Movies";
        var folderGrant = grants.Add(LocalGrantKind.Folder, "content://tree/movies", folderKey, "Movies", BaseTime);
        var expectedPath = LocalFilePath.Combine(LocalFilePath.ForFolder(folderGrant.Id, "Movies"), "Sub/Clip.mkv");
        files.Existing.Add(expectedPath);

        var resolved = opener.Resolve(new LocalFileCandidate(
            "content://doc/clip", folderKey + "/Sub/Clip.mkv", "Clip.mkv", 1024, BaseTime));

        Assert.Equal(expectedPath, resolved);
        Assert.Single(grants.List());
    }

    [Fact]
    public void Same_document_reuses_its_number()
    {
        var first = opener.Resolve(new LocalFileCandidate(
            "content://doc/v1", "auth|doc:1", "Clip.mkv", 1024, BaseTime));
        var second = opener.Resolve(new LocalFileCandidate(
            "content://doc/v2", "auth|doc:1", "Clip.mkv", 1024, BaseTime));

        Assert.Equal(first, second);
        var grant = Assert.Single(grants.List());
        Assert.Equal("content://doc/v2", grant.SystemUri);
    }

    [Fact]
    public void Matches_by_name_size_and_second_when_the_key_differs()
    {
        const string folderKey = "com.android.externalstorage.documents|primary:Movies";
        var folderGrant = grants.Add(LocalGrantKind.Folder, "content://tree/movies", folderKey, "Movies", BaseTime);
        var folderPath = LocalFilePath.Combine(LocalFilePath.ForFolder(folderGrant.Id, "Movies"), "Clip.mkv");
        files.Existing.Add(folderPath);
        items.GetOrAdd(new VideoIdentity(folderPath, 2048, BaseTime.AddMilliseconds(456)));

        // Different provider key and second-precision timestamp (ms truncated to 0).
        var resolved = opener.Resolve(new LocalFileCandidate(
            "content://media/video/99", "com.android.providers.media.documents|video:99", "clip.mkv", 2048, BaseTime));

        Assert.Equal(folderPath, resolved);
        Assert.Single(grants.List());
    }

    [Fact]
    public void Without_a_time_two_matches_create_a_new_record()
    {
        var g1 = grants.Add(LocalGrantKind.File, "content://a", "auth|a", "Clip.mkv", BaseTime);
        var g2 = grants.Add(LocalGrantKind.File, "content://b", "auth|b", "Clip.mkv", BaseTime);
        var p1 = LocalFilePath.ForFile(g1.Id, "Clip.mkv");
        var p2 = LocalFilePath.ForFile(g2.Id, "Clip.mkv");
        items.GetOrAdd(new VideoIdentity(p1, 4096, BaseTime));
        items.GetOrAdd(new VideoIdentity(p2, 4096, BaseTime.AddHours(1)));

        var resolved = opener.Resolve(new LocalFileCandidate(
            "content://c", null, "Clip.mkv", 4096, null));

        Assert.NotEqual(p1, resolved);
        Assert.NotEqual(p2, resolved);
        Assert.Equal(3, grants.List().Count);
    }

    [Fact]
    public void Record_in_an_unreachable_folder_moves_to_the_picked_file()
    {
        const string folderKey = "com.android.externalstorage.documents|primary:Movies";
        var folderGrant = grants.Add(LocalGrantKind.Folder, "content://tree/movies", folderKey, "Movies", BaseTime);
        var folderPath = LocalFilePath.Combine(LocalFilePath.ForFolder(folderGrant.Id, "Movies"), "Clip.mkv");
        // Not in files.Existing -> folder is unreachable.
        var original = items.GetOrAdd(new VideoIdentity(folderPath, 8192, BaseTime));

        var resolved = opener.Resolve(new LocalFileCandidate(
            "content://picked/clip", "other|doc:7", "Clip.mkv", 8192, BaseTime));

        Assert.NotEqual(folderPath, resolved);
        var moved = items.Find(original.Id);
        Assert.NotNull(moved);
        Assert.Equal(resolved, moved.Path);
    }

    [Fact]
    public void Repick_rejects_a_different_size()
    {
        var path = opener.Resolve(new LocalFileCandidate("content://old", "auth|1", "Clip.mkv", 5000, BaseTime));
        items.GetOrAdd(new VideoIdentity(path, 5000, BaseTime));

        var rejected = opener.Repick(path, new LocalFileCandidate("content://wrong", "auth|2", "Clip.mkv", 6000, BaseTime));
        Assert.False(rejected);
        Assert.Equal("content://old", Assert.Single(grants.List()).SystemUri);

        var accepted = opener.Repick(path, new LocalFileCandidate("content://new", "auth|3", "Renamed.mkv", 5000, BaseTime));
        Assert.True(accepted);
        Assert.Equal("content://new", Assert.Single(grants.List()).SystemUri);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    private sealed class FakeLocalFiles : ILocalFileAccess
    {
        public HashSet<string> Existing { get; } = new(StringComparer.OrdinalIgnoreCase);
        public IReadOnlyList<MediaFileInfo>? ListVideos(string rootPath, IProgress<int>? checkedFiles, CancellationToken ct) => [];
        public bool Exists(string path) => Existing.Contains(path);
        public MediaFileInfo? Find(string path) => null;
        public Stream OpenRead(string path) => throw new NotSupportedException();
        public IReadOnlyList<LocalSiblingFile> ListSubtitles(string videoPath) => [];
    }

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }
}
