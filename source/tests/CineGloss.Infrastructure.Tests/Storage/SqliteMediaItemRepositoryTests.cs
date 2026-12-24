using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Storage;

public sealed class SqliteMediaItemRepositoryTests : IDisposable
{
    private readonly string directory = TestPaths.NewTempDirectory();

    [Fact]
    public void GetOrAdd_creates_then_reuses_id()
    {
        var repository = CreateRepository();
        var identity = CreateIdentity("Sample.mkv");
        var item = repository.GetOrAdd(identity);
        Assert.Equal(item.Id, repository.GetOrAdd(identity).Id);
        Assert.Equal("Sample", item.Title);
        Assert.Equal(item, repository.Find(item.Id));
    }

    [Fact]
    public void Path_match_ignores_case_and_updates_identity()
    {
        var repository = CreateRepository();
        var item = repository.GetOrAdd(CreateIdentity("Sample.mkv"));
        var identity = CreateIdentity("sample.MKV") with { Size = 200, LastWriteTimeUtc = item.LastWriteTimeUtc.AddDays(1) };
        var updated = repository.GetOrAdd(identity);
        Assert.Equal(item.Id, updated.Id);
        Assert.Equal(identity.Size, updated.Size);
        Assert.Equal(identity.LastWriteTimeUtc, updated.LastWriteTimeUtc);
        Assert.Equal(updated, repository.Find(updated.Id));
    }

    [Fact]
    public void Find_unknown_returns_null() => Assert.Null(CreateRepository().Find("missing"));

    [Fact]
    public void Identification_is_written_on_add()
    {
        var repository = CreateRepository();
        var item = repository.GetOrAdd(CreateIdentity("Example.Show.S02E05.mkv"));
        Assert.Equal("tv:example show", item.Identification?.SeriesKey);
        Assert.Equal(item.Identification, repository.Find(item.Id)?.Identification);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Existing_rows_are_backfilled(bool useFind)
    {
        var database = new SqliteDatabase(Path.Combine(directory, "test.db"));
        var repository = new SqliteMediaItemRepository(database);
        var identity = CreateIdentity("Example.Show.S02E05.mkv");
        var created = repository.GetOrAdd(identity);
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE media_item SET kind = NULL, identified_title = NULL, year = NULL, season = NULL, episode = NULL, series_key = NULL, identify_version = NULL";
        command.ExecuteNonQuery();

        var result = useFind ? repository.Find(created.Id) : repository.GetOrAdd(identity);
        Assert.Equal(created.Id, result?.Id);
        Assert.Equal(created.Identification, result?.Identification);
        command.CommandText = "SELECT identify_version FROM media_item";
        Assert.Equal((long)CineGloss.Core.Library.FileNameIdentifier.Version, command.ExecuteScalar());
    }

    [Fact]
    public void Find_includes_title_binding()
    {
        var database = new SqliteDatabase(Path.Combine(directory, "binding.db"));
        var items = new SqliteMediaItemRepository(database);
        var library = new SqliteLibraryRepository(database);
        var now = DateTimeOffset.UtcNow;
        var root = library.AddRoot(@"D:\TV", now);
        var path = @"D:\TV\Sample.Show.S01E01.mkv";
        library.ApplyScan(root.Id, new CineGloss.Core.Library.ScanChanges([
            new CineGloss.Core.Library.ScannedFile(new CineGloss.Core.Library.MediaFileInfo(path, 100, now),
                CineGloss.Core.Library.FileNameIdentifier.Identify(path), CineGloss.Core.Library.FileNameIdentifier.Version)
        ], []), _ => true, now);
        var mediaId = Assert.Single(library.ListFiles(root.Id)).MediaId;
        var titleId = Assert.Single(library.ListTitles(CineGloss.Core.Library.MediaKind.Tv)).Id;
        library.SaveMetadata(titleId, new CineGloss.Core.Library.MediaMetadata(
            CineGloss.Core.Library.MediaKind.Tv, 202, "示例剧集", "Sample Show", "简介", 8.0,
            ["剧情"], "2015-04-12", null, 5, null, null, ["Jon"]), [], new CineGloss.Core.Library.MetadataImages(null, null, null), false, now);

        var found = items.Find(mediaId);
        Assert.NotNull(found?.Binding);
        Assert.Equal(202, found.Binding.TmdbId);
        Assert.Equal("示例剧集", found.Binding.Title);
        Assert.Equal(["Jon"], found.Binding.Characters);
    }

    [Fact]
    public void Find_reads_saved_server_frame_file()
    {
        var database = new SqliteDatabase(Path.Combine(directory, "frames.db"));
        var items = new SqliteMediaItemRepository(database);
        var servers = new SqliteMediaServerRepository(database);
        var now = DateTimeOffset.UnixEpoch;
        var server = servers.Upsert(new(new(ServerKind.Jellyfin, "http://localhost:8096", "server", "NAS", "12.4"),
            "u", "User", "fake"), now);
        var movie = new ServerItem("movie", ServerItemType.Movie, "Film") { Images = new(null, "frame-v1", null) };
        var applied = servers.ApplySync(server.Id, new([new(movie, MediaKind.Movie)], [new(movie, null, "lib")]), now);
        var mediaId = Assert.Single(applied.FramesToFetch).MediaId;

        Assert.Null(items.Find(mediaId)?.FrameFile);
        servers.SaveMediaFrame(mediaId, "srv-server-movie-frame-v1.jpg");

        Assert.Equal("srv-server-movie-frame-v1.jpg", items.Find(mediaId)?.FrameFile);
    }

    [Fact]
    public void Local_addresses_are_stored_unchanged()
    {
        var repository = CreateRepository();
        const string address = "cinegloss-local://12/剧集/狂飙/E01.mkv";
        var item = repository.GetOrAdd(new VideoIdentity(address, 512, DateTimeOffset.UnixEpoch));

        Assert.Equal(address, item.Path);
        Assert.Equal(item.Id, repository.GetOrAdd(new VideoIdentity(address, 512, DateTimeOffset.UnixEpoch)).Id);
    }

    [Fact]
    public void Windows_paths_keep_their_existing_form()
    {
        var repository = CreateRepository();
        var relative = Path.Combine(".", "relative-test-sample.mkv");
        var expected = Path.GetFullPath(relative);

        var first = repository.GetOrAdd(new VideoIdentity(relative, 100, DateTimeOffset.UnixEpoch));
        var second = repository.GetOrAdd(new VideoIdentity(expected, 100, DateTimeOffset.UnixEpoch));

        Assert.Equal(expected, first.Path);
        Assert.Equal(first.Id, second.Id);
    }

    private SqliteMediaItemRepository CreateRepository() => new(new SqliteDatabase(Path.Combine(directory, "test.db")));

    private VideoIdentity CreateIdentity(string name) => new(Path.Combine(directory, name), 100, DateTimeOffset.UnixEpoch);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(directory, recursive: true);
    }
}
