using System.Net;
using System.Text;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Infrastructure.MediaServers;
using CineGloss.Infrastructure.MediaServers.Http;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CineGloss.Infrastructure.Tests.MediaServers;

public sealed class ServerPlaybackReporterTests : IDisposable
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch.AddDays(1);
    private readonly string directory = TestPaths.NewTempDirectory();
    private readonly SqliteMediaServerRepository repository;
    private readonly SqliteWatchHistoryRepository history;
    private readonly Handler handler = new();
    private readonly MediaServerHttp http;
    private readonly ServerPlaybackReporter reporter;
    private readonly long serverId;
    private readonly ServerMediaRef media;
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    public ServerPlaybackReporterTests()
    {
        var database = new SqliteDatabase(Path.Combine(directory, "test.db"));
        repository = new(database);
        serverId = repository.Upsert(new(new(ServerKind.Jellyfin, "http://nas.invalid", "s", "NAS", "12.4"), "u", "User", "fake"), Now).Id;
        var movie = new ServerItem("movie", ServerItemType.Movie, "Film");
        var second = new ServerItem("second", ServerItemType.Movie, "Second");
        repository.ApplySync(serverId, new([new(movie, MediaKind.Movie), new(second, MediaKind.Movie)],
            [new(movie, null, "lib"), new(second, null, "lib")]), Now);
        media = repository.FindMedia(ServerItemPath.Format("s", "movie"))!;
        history = new(database);
        history.Save(new(media.MediaId, Now, TimeSpan.Zero, null, false));
        http = new MediaServerHttp(handler);
        var log = new Log();
        var options = new MediaBrowserClientOptions("device", "1", () => "id");
        reporter = new(repository, new MediaServerClients(new(http, options, log), new(http, options, log)), new Secrets(), new(), new Clock(), log);
    }

    [Fact]
    public async Task Local_media_sends_nothing()
    {
        reporter.Started("local", TimeSpan.Zero);
        await reporter.ReplayAsync(serverId, Ct);
        Assert.Empty(handler.Paths);
    }

    [Fact]
    public async Task Stopped_completed_marks_played_and_records_push()
    {
        reporter.Started(media.MediaId, TimeSpan.Zero);
        reporter.Stopped(media.MediaId, TimeSpan.FromMinutes(1), true);
        await reporter.ReplayAsync(serverId, Ct);
        Assert.Equal(["/Sessions/Playing", "/Sessions/Playing/Stopped", "/UserPlayedItems/movie"], handler.Paths);
        Assert.Equal(Now, repository.GetPushedUtc(media.MediaId));
    }

    [Fact]
    public async Task Network_failure_saves_pending_and_notifies_once()
    {
        handler.Offline = true;
        var notices = new List<ServerNotice>();
        reporter.Notice += (_, notice) => notices.Add(notice);
        reporter.Started(media.MediaId, TimeSpan.Zero);
        reporter.Stopped(media.MediaId, TimeSpan.FromMinutes(1), false);
        await Assert.ThrowsAsync<MediaServerException>(() => reporter.ReplayAsync(serverId, Ct));
        Assert.Equal(ServerState.Offline, repository.Find(serverId)?.State);
        Assert.Equal(TimeSpan.FromMinutes(1), Assert.Single(repository.ListPending(serverId)).Position);
        Assert.Equal(ServerNoticeKind.ProgressDeferred, Assert.Single(notices).Kind);
    }

    [Fact]
    public async Task Unauthorized_marks_expired_and_notifies()
    {
        handler.Unauthorized = true;
        var notices = new List<ServerNotice>();
        reporter.Notice += (_, notice) => notices.Add(notice);
        reporter.Started(media.MediaId, TimeSpan.Zero);
        await reporter.ReplayAsync(serverId, Ct);
        Assert.Equal(ServerState.Expired, repository.Find(serverId)?.State);
        Assert.Equal(ServerNoticeKind.LoginExpired, Assert.Single(notices).Kind);
        Assert.Empty(repository.ListPending(serverId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Replay_discards_newer_remote_or_sends_start_and_stop(bool remoteIsNewer)
    {
        handler.RemoteDate = remoteIsNewer ? Now.AddSeconds(1) : null;
        repository.SavePending(new(media.MediaId, media.ItemId, media.MediaSourceId, TimeSpan.FromMinutes(1), false, Now));
        await reporter.ReplayAsync(serverId, Ct);
        Assert.Empty(repository.ListPending(serverId));
        Assert.Equal(remoteIsNewer ? ["/UserItems/movie/UserData"] : new[] { "/UserItems/movie/UserData", "/Sessions/Playing", "/Sessions/Playing/Stopped" }, handler.Paths);
    }

    [Fact]
    public async Task Replay_skips_rows_deleted_meanwhile()
    {
        var other = repository.FindMedia(ServerItemPath.Format("s", "second"))!;
        repository.SavePending(new(media.MediaId, media.ItemId, media.MediaSourceId, TimeSpan.FromMinutes(1), false, Now));
        repository.SavePending(new(other.MediaId, other.ItemId, other.MediaSourceId, TimeSpan.FromMinutes(1), false, Now.AddSeconds(1)));
        handler.OnSend = path =>
        {
            if (path == "/Sessions/Playing")
                history.Delete(other.MediaId, Now.AddMinutes(1));
        };

        await reporter.ReplayAsync(serverId, Ct);

        Assert.Equal(["/UserItems/movie/UserData", "/Sessions/Playing", "/Sessions/Playing/Stopped"], handler.Paths);
        Assert.Empty(repository.ListPending(serverId));
    }

    public void Dispose()
    {
        reporter.Dispose();
        http.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(directory, recursive: true);
    }

    private sealed class Handler : HttpMessageHandler
    {
        public List<string> Paths { get; } = [];
        public bool Offline { get; set; }
        public bool Unauthorized { get; set; }
        public DateTimeOffset? RemoteDate { get; set; }
        public Action<string>? OnSend { get; set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = request.RequestUri!.AbsolutePath;
            Paths.Add(path);
            OnSend?.Invoke(path);
            if (Offline)
                throw new HttpRequestException();
            if (Unauthorized)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
            var data = RemoteDate is { } date ? $$"""{"LastPlayedDate":"{{date:O}}"}""" : "{}";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(data, Encoding.UTF8, "application/json") });
        }
    }

    private sealed class Clock : IClock { public DateTimeOffset UtcNow => Now; }
    private sealed class Log : IAppLog { public void Write(string eventName, string fields) { } }
    private sealed class Secrets : ISecretStore
    {
        public string? Read(string key) => "fake";
        public void Write(string key, string secret) => throw new NotSupportedException();
        public void Delete(string key) => throw new NotSupportedException();
    }
}
