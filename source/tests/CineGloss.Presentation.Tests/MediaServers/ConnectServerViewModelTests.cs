using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;
using CineGloss.Presentation.MediaServers;
using CineGloss.Presentation.Tests.Fakes;
using Xunit;

namespace CineGloss.Presentation.Tests.MediaServers;

public sealed class ConnectServerViewModelTests
{
    private static readonly ServerEndpoint Endpoint = new(ServerKind.Jellyfin, "http://localhost:8096/", "server", "Test", "10.9");
    private static readonly ServerLibrary Movies = new("m", "Movies", MediaKind.Movie, 2, true);
    private static readonly ServerLibrary Shows = new("s", "Shows", MediaKind.Tv, 3, true);
    private readonly ServerFixture data = new();
    private ConnectServerViewModel Create() => new(data, data, data, data, data, new(), new FixedClock());

    [Fact]
    public async Task Default_texts_keep_windows_wording()
    {
        var model = Create();
        data.ProbeError = MediaServerError.Unreachable;
        await model.NextAsync(TestContext.Current.CancellationToken);
        Assert.Contains("电脑和服务器", model.AddressError);
    }

    [Fact]
    public async Task Platform_texts_replace_device_and_hint()
    {
        var model = new ConnectServerViewModel(data, data, data, data, data, new(), new FixedClock(),
            new ConnectServerTexts("页面顶部的“同步中”标记会显示进度", "这台设备"));
        data.ProbeError = MediaServerError.Unreachable;
        await model.NextAsync(TestContext.Current.CancellationToken);
        Assert.Contains("这台设备和服务器", model.AddressError);
        data.ProbeError = null;
        await LoginAsync(model);
        Assert.Equal(ConnectStep.Libraries, model.Step);
        foreach (var library in model.Libraries)
            library.IsSelected = true;
        await model.FinishAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ConnectStep.Done, model.Step);
        Assert.Contains("页面顶部的“同步中”标记会显示进度", model.DoneText);
    }

    [Fact]
    public async Task Typing_address_clears_discovered_selection()
    {
        var model = Create();
        await model.StartAsync(TestContext.Current.CancellationToken);
        model.SelectedDiscovered = Assert.Single(model.Discovered);
        model.Address = "http://second.example";
        Assert.Null(model.SelectedDiscovered);
    }

    [Theory]
    [InlineData(MediaServerError.Unreachable, "连不上这个地址。检查地址和端口，以及电脑和服务器是否在同一个网络。")]
    [InlineData(MediaServerError.NotMediaServer, "这个地址上不是 Jellyfin 或 Emby 服务器。")]
    [InlineData(MediaServerError.TooOld, "服务器版本过旧，需要 Jellyfin 10.9 或 Emby 4.8 以上。")]
    public async Task Probe_errors_map_to_spec_text(MediaServerError error, string text)
    {
        var model = Create();
        data.ProbeError = error;
        await model.NextAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ConnectStep.Find, model.Step);
        Assert.Equal(text, model.AddressError);
    }

    [Fact]
    public async Task Login_failure_sets_password_error()
    {
        var model = Create();
        data.LoginError = MediaServerError.BadCredentials;
        await LoginAsync(model);
        Assert.Equal(ConnectStep.Login, model.Step);
        Assert.Equal("用户名或密码错误。", model.PasswordError);
        Assert.Null(data.Info);
    }

    [Fact]
    public async Task Locked_out_shows_lockout_text()
    {
        var model = Create();
        data.LoginError = MediaServerError.LockedOut;
        await LoginAsync(model);
        Assert.Equal(ConnectStep.Login, model.Step);
        Assert.Equal("这个账户暂时被服务器锁定了，通常是密码输错次数太多。等几分钟再试，或请服务器管理员解除锁定。", model.PasswordError);
        Assert.Null(data.Info);
    }

    [Fact]
    public async Task Login_saves_token_and_lists_libraries_all_selected()
    {
        var model = Create();
        await LoginAsync(model);
        Assert.Equal(ConnectStep.Libraries, model.Step);
        Assert.Equal("token", data.Read(MediaServerSecrets.TokenKey(Endpoint.ServerId)));
        Assert.Equal(new[] { Movies.Id, Shows.Id }, model.Libraries.Select(item => item.Value.Id));
        Assert.All(model.Libraries, item => Assert.True(item.IsSelected));
    }

    [Fact]
    public async Task Finish_disabled_when_nothing_selected()
    {
        var model = Create();
        await LoginAsync(model);
        foreach (var item in model.Libraries)
            item.IsSelected = false;
        Assert.False(model.CanFinish);
        await model.FinishAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ConnectStep.Libraries, model.Step);
        Assert.Empty(data.Queued);
    }

    [Fact]
    public async Task Finish_saves_libraries_and_queues_sync()
    {
        var model = Create();
        await LoginAsync(model);
        model.Libraries[0].IsSelected = false;
        await model.FinishAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ConnectStep.Done, model.Step);
        Assert.Contains("正在同步 3 部影片", model.DoneText);
        Assert.Equal(new[] { Movies with { IsSelected = false }, Shows }, data.StoredLibraries);
        Assert.Equal(data.Info!.Id, Assert.Single(data.Queued));
    }

    [Fact]
    public async Task Back_walks_steps_and_closes_on_first()
    {
        var model = Create();
        await LoginAsync(model);
        Assert.True(model.Back());
        Assert.Equal(ConnectStep.Login, model.Step);
        Assert.True(model.Back());
        Assert.Equal(ConnectStep.Find, model.Step);
        Assert.False(model.Back());
    }

    [Fact]
    public async Task Relogin_starts_at_login_and_updates_existing_server()
    {
        var model = Create();
        await LoginAsync(model);
        var previous = data.Info!;
        var relogin = Create();
        var ct = TestContext.Current.CancellationToken;
        await relogin.StartReloginAsync(previous, ct);
        Assert.Equal(ConnectStep.Login, relogin.Step);
        Assert.False(relogin.Back());
        relogin.UserName = "updated";
        await relogin.LoginAsync("", ct);
        Assert.Equal(previous.Id, data.Info!.Id);
        Assert.Equal("updated", data.Info.UserName);
    }

    [Fact]
    public async Task Libraries_mode_keeps_stored_selection_and_hides_progress()
    {
        var model = Create();
        await LoginAsync(model);
        data.StoredLibraries = [Movies with { IsSelected = false }, Shows];
        var libraries = Create();
        await libraries.StartLibrariesAsync(data.Info!, TestContext.Current.CancellationToken);
        Assert.Equal(ConnectStep.Libraries, libraries.Step);
        Assert.False(libraries.ShowsProgress);
        Assert.False(libraries.Libraries[0].IsSelected);
        Assert.True(libraries.Libraries[1].IsSelected);
        Assert.False(libraries.Back());
    }

    private static async Task LoginAsync(ConnectServerViewModel model)
    {
        var ct = TestContext.Current.CancellationToken;
        model.Address = Endpoint.Address;
        await model.NextAsync(ct);
        model.UserName = "tester";
        await model.LoginAsync("", ct);
    }

    private sealed class ServerFixture : IServerProbe, IMediaServerClients, IMediaServerClient,
        IMediaServerRepository, ISecretStore, ILibraryService
    {
        private readonly Dictionary<string, string> secrets = new();
        public MediaServerInfo? Info { get; private set; }
        public MediaServerError? ProbeError { get; set; }
        public MediaServerError? LoginError { get; set; }
        public IReadOnlyList<ServerLibrary> StoredLibraries { get; set; } = [];
        public IReadOnlyCollection<long> Queued { get; private set; } = [];
        public ServerKind Kind => Endpoint.Kind;
        public bool IsScanning => false;
        public LibraryScanStatus ScanStatus => LibraryScanStatus.Idle;
        public IReadOnlyList<LibraryRoot> Roots => [];
        public event EventHandler? ScanStatusChanged { add { } remove { } }

        public Task<ServerEndpoint> ProbeAsync(string address, CancellationToken ct) =>
            ProbeError is { } error ? Task.FromException<ServerEndpoint>(new MediaServerException(error)) : Task.FromResult(Endpoint);

        public Task<IReadOnlyList<DiscoveredServer>> DiscoverAsync(TimeSpan window, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<DiscoveredServer>>([new(Kind, Endpoint.ServerId, Endpoint.Name, Endpoint.Address)]);

        public Task<ServerSession> LoginAsync(ServerEndpoint endpoint, string userName, string password, CancellationToken ct) =>
            LoginError is { } error ? Task.FromException<ServerSession>(new MediaServerException(error)) :
                Task.FromResult(new ServerSession(endpoint, "user", userName, "token"));

        public Task<IReadOnlyList<ServerLibrary>> GetLibrariesAsync(ServerConnection connection, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ServerLibrary>>([Movies, Shows]);

        public MediaServerInfo Upsert(ServerSession session, DateTimeOffset utc)
        {
            Info = new(Info?.Id ?? 1, Kind, Endpoint.ServerId, Endpoint.Name, Endpoint.Address, session.UserId, session.UserName, utc);
            return Info;
        }

        public IReadOnlyList<MediaServerInfo> List() => Info is null ? [] : [Info];
        public IMediaServerClient Get(ServerKind kind) => this;
        public IReadOnlyList<ServerLibrary> ListLibraries(long serverRowId) => StoredLibraries;
        public void SaveLibraries(long serverRowId, IReadOnlyList<ServerLibrary> libraries) => StoredLibraries = libraries;
        public void SyncServers(IReadOnlyCollection<long>? serverRowIds) => Queued = serverRowIds ?? [];
        public string? Read(string key) => secrets.GetValueOrDefault(key);
        public void Write(string key, string secret) => secrets[key] = secret;
        public void Delete(string key) => secrets.Remove(key);

        public Task LogoutAsync(ServerConnection connection, CancellationToken ct) => throw new NotSupportedException();
        public Task<ServerItemPage> GetItemsAsync(ServerConnection connection, ServerItemQuery query, CancellationToken ct) => throw new NotSupportedException();
        public Task<ServerItem?> GetItemAsync(ServerConnection connection, string itemId, CancellationToken ct) => throw new NotSupportedException();
        public Task<ServerUserData?> GetUserDataAsync(ServerConnection connection, string itemId, CancellationToken ct) => throw new NotSupportedException();
        public Task ReportAsync(ServerConnection connection, PlaybackReport report, CancellationToken ct) => throw new NotSupportedException();
        public Task MarkPlayedAsync(ServerConnection connection, string itemId, CancellationToken ct) => throw new NotSupportedException();
        public Task PingAsync(ServerConnection connection, CancellationToken ct) => throw new NotSupportedException();
        public Uri StreamUri(ServerConnection connection, string itemId, string mediaSourceId) => throw new NotSupportedException();
        public Uri SubtitleUri(ServerConnection connection, string itemId, string mediaSourceId, int streamIndex, string format) => throw new NotSupportedException();
        public Uri ImageUri(ServerConnection connection, string itemId, string imageType, string tag, int maxWidth) => throw new NotSupportedException();
        public IReadOnlyList<KeyValuePair<string, string>> AuthHeaders(ServerConnection connection) => throw new NotSupportedException();
        public Task<Stream> DownloadAsync(ServerConnection connection, Uri uri, CancellationToken ct) => throw new NotSupportedException();
        public MediaServerInfo? Find(long id) => throw new NotSupportedException();
        public void Remove(long id) => throw new NotSupportedException();
        public void SetState(long serverRowId, ServerState state, DateTimeOffset utc) => throw new NotSupportedException();
        public ServerSyncApplied ApplySync(long serverRowId, ServerSyncBatch batch, DateTimeOffset utc) => throw new NotSupportedException();
        public void SaveTitleImages(long titleId, string? posterFile, string? backdropFile, string? logoFile, string tagsSignature) => throw new NotSupportedException();
        public void SaveMediaFrame(string mediaId, string frameFile) => throw new NotSupportedException();
        public string? GetTitleImageSignature(long titleId) => throw new NotSupportedException();
        public void ApplyRemoteProgress(string mediaId, WatchRecord record) => throw new NotSupportedException();
        public DateTimeOffset? GetPushedUtc(string mediaId) => throw new NotSupportedException();
        public DateTimeOffset? GetHistoryDeletedUtc(string mediaId) => throw new NotSupportedException();
        public void MarkPushed(string mediaId, DateTimeOffset utc) => throw new NotSupportedException();
        public void SavePending(PendingProgress pending) => throw new NotSupportedException();
        public IReadOnlyList<PendingProgress> ListPending(long serverRowId) => throw new NotSupportedException();
        public void DeletePending(string mediaId) => throw new NotSupportedException();
        public ServerMediaRef? FindMedia(string path) => throw new NotSupportedException();
        public ServerMediaRef? FindMediaById(string mediaId) => throw new NotSupportedException();
        public LibraryRoot AddFolder(string path) => throw new NotSupportedException();
        public void RemoveFolder(long rootId) => throw new NotSupportedException();
        public void RescanAll() => throw new NotSupportedException();
    }
}
