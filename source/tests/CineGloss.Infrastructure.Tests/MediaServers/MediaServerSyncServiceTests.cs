using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Infrastructure.MediaServers;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CineGloss.Infrastructure.Tests.MediaServers;

public sealed class MediaServerSyncServiceTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 0, 0, 0, TimeSpan.Zero);
    private readonly string directory = TestPaths.NewTempDirectory();
    private readonly SqliteMediaServerRepository repository;
    private readonly SqliteWatchHistoryRepository history;
    private readonly MediaServerStates states = new();
    private readonly FakeServer server = new();
    private readonly IServerSyncRunner runner;
    private readonly MediaServerInfo info;

    public MediaServerSyncServiceTests()
    {
        var database = new SqliteDatabase(Path.Combine(directory, "sync.db"));
        repository = new(database);
        history = new(database);
        info = repository.Upsert(new(new(ServerKind.Jellyfin, "http://nas.invalid", "nas", "NAS", "12.4"), "u", "User", "fake"), Now);
        repository.SaveLibraries(info.Id, [new("movies", "Movies", MediaKind.Movie, 0, true), new("shows", "Shows", MediaKind.Tv, 0, true)]);
        runner = new MediaServerSyncService(repository, server, new Secrets(), history, states,
            new ServerImageCache(Path.Combine(directory, "art"), Path.Combine(directory, "frames"), repository), new EmptyPendingProgressReplayer(), new Clock(), new Log());
    }

    [Fact]
    public async Task Sync_pages_movies_and_episodes_and_applies()
    {
        var progress = new Counts();
        var result = await Sync(progress);
        Assert.Equal(new ServerSyncResult(ServerState.Online, 5, 0, 0), result);
        Assert.Equal([1, 2, 3, 6], progress.Values);
        Assert.Equal(5, repository.Find(info.Id)?.ItemCount);
        Assert.Equal(2, repository.Find(info.Id)?.SelectedLibraryCount);
        Assert.Equal(ServerState.Online, states.Find(info.Id)?.State);
        Assert.False(Assert.Single(repository.ListLibraries(info.Id), library => library.Id == "new").IsSelected);
        Assert.Equal(1, server.ImageDownloads);
        Assert.Equal(0, (await Sync()).Updated);
        Assert.Equal(1, server.ImageDownloads);
        var imported = Assert.Single(history.List());
        Assert.True(imported.FromOtherDevice);
        Assert.Equal(TimeSpan.FromMinutes(1), imported.Record.Position);
    }

    [Fact]
    public async Task Deleted_history_stays_deleted_until_watched_elsewhere()
    {
        await Sync();
        history.Delete(Assert.Single(history.List()).Item.Id, Now);
        await Sync();
        Assert.Empty(history.List());

        server.LastPlayed = Now.AddMinutes(5);
        await Sync();
        Assert.Equal(Now.AddMinutes(5), Assert.Single(history.List()).Record.LastWatchedUtc);
    }

    [Fact]
    public async Task Frame_download_failure_does_not_fail_sync()
    {
        server.IncludeFrames = true;
        server.FailFirstFrame = true;
        Assert.Equal(ServerState.Online, (await Sync()).State);

        var frames = Path.Combine(directory, "frames");
        Assert.False(File.Exists(Path.Combine(frames, "srv-nas-e1-frame-still.jpg")));
        Assert.True(File.Exists(Path.Combine(frames, "srv-nas-e2-frame-still.jpg")));

        server.FailFirstFrame = false;
        Assert.Equal(ServerState.Online, (await Sync()).State);
        Assert.True(File.Exists(Path.Combine(frames, "srv-nas-e1-frame-still.jpg")));
    }

    [Fact]
    public async Task Keeps_items_when_server_goes_offline_mid_sync()
    {
        await Sync();
        server.PageError = MediaServerError.Unreachable;
        Assert.Equal(ServerState.Offline, (await Sync()).State);
        Assert.Equal(5, repository.Find(info.Id)?.ItemCount);
        Assert.Equal(ServerState.Offline, states.Find(info.Id)?.State);
    }

    [Fact]
    public async Task Unauthorized_marks_expired()
    {
        server.PageError = MediaServerError.Unauthorized;
        Assert.Equal(ServerState.Expired, (await Sync()).State);
        Assert.Equal(ServerState.Expired, repository.Find(info.Id)?.State);
    }

    private Task<ServerSyncResult> Sync(Counts? counts = null) => runner.SyncAsync(info.Id, counts ?? new(), TestContext.Current.CancellationToken);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(directory, recursive: true);
    }

    private sealed class Counts : IProgress<int>
    {
        public List<int> Values { get; } = [];
        public void Report(int value) => Values.Add(value);
    }

    private sealed class Clock : IClock { public DateTimeOffset UtcNow => Now; }
    private sealed class Log : IAppLog { public void Write(string eventName, string fields) { } }
    private sealed class Secrets : ISecretStore
    {
        public string? Read(string key) => "fake";
        public void Write(string key, string secret) => throw new NotSupportedException();
        public void Delete(string key) => throw new NotSupportedException();
    }

    private sealed class FakeServer : IMediaServerClient, IMediaServerClients
    {
        public int ImageDownloads { get; private set; }
        public bool IncludeFrames { get; set; }
        public DateTimeOffset LastPlayed { get; set; } = Now;
        public bool FailFirstFrame { get; set; }
        public MediaServerError? PageError { get; set; }
        public ServerKind Kind => ServerKind.Jellyfin;
        public IMediaServerClient Get(ServerKind kind) => this;
        public Task<IReadOnlyList<ServerLibrary>> GetLibrariesAsync(ServerConnection c, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ServerLibrary>>([new("movies", "Movies", MediaKind.Movie, 2, true),
                new("shows", "Shows", MediaKind.Tv, 1, true), new("new", "New", MediaKind.Movie, 1, true)]);
        public Task<ServerItemPage> GetItemsAsync(ServerConnection c, ServerItemQuery query, CancellationToken ct)
        {
            if (query.StartIndex > 0 && PageError is { } error)
                throw new MediaServerException(error);
            return Task.FromResult<ServerItemPage>(query.Type switch
            {
                ServerItemType.Series => new([new("series", ServerItemType.Series, "Sample Show")], 1),
                ServerItemType.Episode => new(Enumerable.Range(1, 3).Select(index => new ServerItem($"e{index}", ServerItemType.Episode, $"Episode {index}")
                {
                    SeriesId = "series", SeasonNumber = 1, EpisodeNumber = index,
                    Images = new(IncludeFrames ? "still" : null, null, null)
                }).ToArray(), 3),
                _ when query.StartIndex == 0 => new([new ServerItem("one", ServerItemType.Movie, "First")
                { Images = new("poster", null, null), UserData = new(TimeSpan.FromMinutes(1).Ticks, false, LastPlayed) }], 501),
                _ => new([new("two", ServerItemType.Movie, "Second")], 501)
            });
        }
        public Uri ImageUri(ServerConnection c, string itemId, string imageType, string tag, int maxWidth) => new($"http://nas.invalid/image/{itemId}/{maxWidth}");
        public Task<Stream> DownloadAsync(ServerConnection c, Uri uri, CancellationToken ct)
        {
            if (FailFirstFrame && uri.AbsolutePath == "/image/e1/480")
                throw new MediaServerException(MediaServerError.Failed);
            if (!IncludeFrames)
                ImageDownloads++;
            return Task.FromResult<Stream>(new MemoryStream([0]));
        }
        public Task<ServerSession> LoginAsync(ServerEndpoint endpoint, string userName, string password, CancellationToken ct) => throw new NotSupportedException();
        public Task LogoutAsync(ServerConnection c, CancellationToken ct) => throw new NotSupportedException();
        public Task<ServerItem?> GetItemAsync(ServerConnection c, string itemId, CancellationToken ct) => throw new NotSupportedException();
        public Task<ServerUserData?> GetUserDataAsync(ServerConnection c, string itemId, CancellationToken ct) => throw new NotSupportedException();
        public Task ReportAsync(ServerConnection c, PlaybackReport report, CancellationToken ct) => throw new NotSupportedException();
        public Task MarkPlayedAsync(ServerConnection c, string itemId, CancellationToken ct) => throw new NotSupportedException();
        public Task PingAsync(ServerConnection c, CancellationToken ct) => throw new NotSupportedException();
        public Uri StreamUri(ServerConnection c, string itemId, string mediaSourceId) => throw new NotSupportedException();
        public Uri SubtitleUri(ServerConnection c, string itemId, string mediaSourceId, int streamIndex, string format) => throw new NotSupportedException();
        public IReadOnlyList<KeyValuePair<string, string>> AuthHeaders(ServerConnection c) => throw new NotSupportedException();
    }
}
