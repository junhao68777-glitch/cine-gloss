using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Storage;

public sealed class SqliteMediaServerRepositoryTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 0, 0, 0, TimeSpan.Zero);
    private readonly string directory = TestPaths.NewTempDirectory();
    private readonly SqliteDatabase database;
    private readonly SqliteMediaServerRepository servers;
    private readonly SqliteLibraryRepository library;
    private readonly SqliteWatchHistoryRepository history;

    public SqliteMediaServerRepositoryTests()
    {
        database = new SqliteDatabase(Path.Combine(directory, "library.db"));
        servers = new(database);
        library = new(database);
        history = new(database);
    }

    [Fact]
    public void ApplySync_lists_frames_by_item_type()
    {
        var server = AddServer();
        var series = new ServerItem("series", ServerItemType.Series, "Sample Show");
        var episode = new ServerItem("episode", ServerItemType.Episode, "Episode")
        {
            Images = new("still", "fanart", null) { Thumb = "thumb" }
        };
        var thumb = Movie() with { Images = new("poster", "fanart", null) { Thumb = "thumb" } };
        var backdrop = Movie() with { Id = "backdrop", Images = new("poster", "fanart", null) };
        var noFrame = Movie() with { Id = "no-frame", Images = new("poster", null, null) };
        var result = servers.ApplySync(server.Id, new(
            [new(series, MediaKind.Tv), new(thumb, MediaKind.Movie), new(backdrop, MediaKind.Movie), new(noFrame, MediaKind.Movie)],
            [new(episode, series.Id, "shows"), new(thumb, null, "movies"), new(backdrop, null, "movies"), new(noFrame, null, "movies")]), Now);

        Assert.Collection(result.FramesToFetch,
            frame => Assert.Equal(("episode", "Primary", "still"), (frame.ItemId, frame.ImageType, frame.Tag)),
            frame => Assert.Equal(("movie", "Thumb", "thumb"), (frame.ItemId, frame.ImageType, frame.Tag)),
            frame => Assert.Equal(("backdrop", "Backdrop", "fanart"), (frame.ItemId, frame.ImageType, frame.Tag)));
    }

    [Fact]
    public void ApplySync_skips_saved_frame_until_tag_changes()
    {
        var server = AddServer();
        var movie = Movie() with { Images = new("poster", null, null) { Thumb = "old" } };
        var frame = Assert.Single(SyncMovie(server.Id, movie).FramesToFetch);
        servers.SaveMediaFrame(frame.MediaId, $"srv-{server.ServerId}-{movie.Id}-frame-old.jpg");

        Assert.Empty(SyncMovie(server.Id, movie).FramesToFetch);
        var changed = movie with { Images = movie.Images with { Thumb = "new" } };
        Assert.Equal(frame with { Tag = "new" }, Assert.Single(SyncMovie(server.Id, changed).FramesToFetch));
    }

    [Fact]
    public void Apply_sync_attaches_to_local_title_with_same_tmdb()
    {
        var local = AddLocal("Sample.Show.S01E01.mkv", MediaKind.Tv);
        Match(local, 1399);
        var server = AddServer();
        var series = new ServerItem("series", ServerItemType.Series, "Sample Show") { TmdbId = 1399 };
        var episode = new ServerItem("episode", ServerItemType.Episode, "First")
        {
            SeriesName = series.Name, SeasonNumber = 1, EpisodeNumber = 1, DateCreated = Now
        };
        servers.ApplySync(server.Id, new([new(series, MediaKind.Tv)], [new(episode, series.Id, "shows")]), Now);

        Assert.Equal(local.Id, Assert.Single(library.ListTitles(MediaKind.Tv)).Id);
        var detail = Assert.IsType<LibraryTitleDetail>(library.GetTitle(local.Id));
        Assert.Equal(2, detail.Files.Count);
        var remote = Assert.Single(detail.Files, file => file.ServerId is not null);
        var media = new SqliteMediaItemRepository(database).GetOrAdd(new(remote.Path, 0, Now));
        Assert.Equal("tv:sample show", media.Identification?.SeriesKey);
        Assert.Equal(server.Id, media.ServerId);
    }

    [Fact]
    public void Apply_sync_creates_server_title_without_tmdb()
    {
        var server = AddServer();
        servers.SaveLibraries(server.Id, [new("movies", "Films", MediaKind.Movie, 1, true)]);
        var item = Movie();
        Assert.Equal(1, SyncMovie(server.Id, item).Added);
        var summary = Assert.Single(library.ListTitles(MediaKind.Movie));
        Assert.True(summary.IsServerOnly);
        Assert.Equal(server.Name, summary.ServerName);
        var detail = Assert.IsType<LibraryTitleDetail>(library.GetTitle(summary.Id));
        Assert.True(detail.IsServerSource);
        Assert.Equal("Films", Assert.Single(detail.Files).ServerLibraryName);
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT group_key FROM library_title";
        Assert.Equal("srv:server:movie", command.ExecuteScalar());
    }

    [Fact]
    public void Apply_sync_marks_unseen_items_missing()
    {
        var server = AddServer();
        SyncMovie(server.Id, Movie());
        Assert.Equal(0, SyncMovie(server.Id, Movie()).Updated);
        Assert.Equal(1, servers.ApplySync(server.Id, new([], []), Now).Missing);
        Assert.Empty(library.ListTitles(MediaKind.Movie));
        Assert.Null(servers.FindMedia(ServerItemPath.Format(server.ServerId, "movie")));
    }

    [Fact]
    public void Save_metadata_merges_server_title()
    {
        var server = AddServer();
        SyncMovie(server.Id, Movie(603));
        var previous = Assert.Single(library.ListTitles(MediaKind.Movie));
        library.SetPreferredSource(previous.Id, server.Id.ToString());
        var local = AddLocal("Sample.Film.1999.mkv", MediaKind.Movie);
        Match(local, 603);

        var merged = Assert.Single(library.ListTitles(MediaKind.Movie));
        Assert.Equal(local.Id, merged.Id);
        var detail = Assert.IsType<LibraryTitleDetail>(library.GetTitle(merged.Id));
        Assert.Equal(2, detail.Files.Count);
        Assert.Equal(server.Id.ToString(), detail.PreferredSource);
        Assert.Null(library.GetTitle(previous.Id));
    }

    [Fact]
    public void Remove_deletes_history_and_keeps_media()
    {
        var server = AddServer();
        var media = SyncAndFind(server);
        servers.ApplyRemoteProgress(media.MediaId, new(media.MediaId, Now, TimeSpan.FromMinutes(2), null, false));
        Assert.True(Assert.Single(history.List()).FromOtherDevice);
        history.Save(new(media.MediaId, Now.AddMinutes(1), TimeSpan.Zero, null, false));
        Assert.False(Assert.Single(history.List()).FromOtherDevice);
        servers.Remove(server.Id);
        Assert.Empty(history.List());
        Assert.NotNull(new SqliteMediaItemRepository(database).Find(media.MediaId));
        Assert.Empty(library.ListTitles(MediaKind.Movie));
    }

    [Fact]
    public void Reconnect_restores_items_by_path()
    {
        var server = AddServer();
        var media = SyncAndFind(server);
        servers.Remove(server.Id);
        var reconnected = AddServer();
        var restored = SyncAndFind(reconnected);
        Assert.Equal(media.MediaId, restored.MediaId);
        Assert.Equal(reconnected.Id, restored.ServerRowId);
    }

    [Fact]
    public void Server_items_are_listed_but_not_probed_or_queued()
    {
        var server = AddServer();
        SyncAndFind(server);
        Assert.True(Assert.Single(library.Search("Sample", 10)).IsServerOnly);
        Assert.Empty(library.ListProbePending(1, 10));
        Assert.Empty(library.ListMetadataPending(true));
    }

    [Fact]
    public void Pending_progress_keeps_latest_per_media()
    {
        var server = AddServer();
        var media = SyncAndFind(server);
        var first = new PendingProgress(media.MediaId, media.ItemId, media.MediaSourceId, TimeSpan.Zero, false, Now);
        var latest = first with { Position = TimeSpan.FromMinutes(1), Completed = true, RecordedUtc = Now.AddMinutes(1) };
        servers.SavePending(first);
        servers.SavePending(latest);
        servers.SavePending(first);
        Assert.Equal(latest, Assert.Single(servers.ListPending(server.Id)));
    }

    [Fact]
    public void Pending_saved_after_deletion_is_ignored()
    {
        var server = AddServer();
        var media = SyncAndFind(server);
        history.Save(new(media.MediaId, Now, TimeSpan.Zero, null, false));
        history.Delete(media.MediaId, Now);
        var pending = new PendingProgress(media.MediaId, media.ItemId, media.MediaSourceId, TimeSpan.FromMinutes(1), false, Now);

        servers.SavePending(pending with { RecordedUtc = Now.AddSeconds(-1) });
        servers.SavePending(pending);
        Assert.Empty(servers.ListPending(server.Id));

        var later = pending with { RecordedUtc = Now.AddSeconds(1) };
        servers.SavePending(later);
        Assert.Equal(later, Assert.Single(servers.ListPending(server.Id)));
    }

    private MediaServerInfo AddServer() => servers.Upsert(
        new(new(ServerKind.Jellyfin, "http://localhost:8096", "server", "Test NAS", "12.4"), "test", "test", "fake"), Now);

    private static ServerItem Movie(int? tmdb = null) => new("movie", ServerItemType.Movie, "Sample Film")
    {
        DateCreated = Now, TmdbId = tmdb, MediaSource = new("source", "mkv", 1000, [])
    };

    private ServerSyncApplied SyncMovie(long serverId, ServerItem item) =>
        servers.ApplySync(serverId, new([new(item, MediaKind.Movie)], [new(item, null, "movies")]), Now);

    private ServerMediaRef SyncAndFind(MediaServerInfo server)
    {
        SyncMovie(server.Id, Movie());
        return Assert.IsType<ServerMediaRef>(servers.FindMedia(ServerItemPath.Format(server.ServerId, "movie")));
    }

    private LibraryTitleSummary AddLocal(string name, MediaKind kind)
    {
        var root = library.AddRoot(Path.Combine(directory, "media"), Now);
        var file = Path.Combine(root.Path, name);
        library.ApplyScan(root.Id, new([new(new(file, 100, Now), FileNameIdentifier.Identify(file), FileNameIdentifier.Version)], []), _ => true, Now);
        return Assert.Single(library.ListTitles(kind), summary => !summary.IsServerOnly);
    }

    private void Match(LibraryTitleSummary local, int tmdb) => library.SaveMetadata(local.Id,
        new(local.Kind, tmdb, local.Title, null, null, null, [], null, null, null, null, null, []), [], new(null, null, null), false, Now);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(directory, recursive: true);
    }
}
