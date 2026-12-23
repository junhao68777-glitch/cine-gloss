using System.Net;
using System.Text;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Infrastructure.MediaServers.Http;
using Xunit;

namespace CineGloss.Infrastructure.Tests.MediaServers;

public sealed class MediaServerClientTests
{
    private const string Address = "http://test.invalid:8096";
    private static readonly MediaBrowserClientOptions Options = new("Device 名", "1.4.0", () => "device-id");
    private readonly RecordingLog log = new();

    [Theory]
    [InlineData(ServerKind.Jellyfin, "/Users/AuthenticateByName", "Authorization", "MediaBrowser")]
    [InlineData(ServerKind.Emby, "/emby/Users/AuthenticateByName", "X-Emby-Authorization", "Emby")]
    public async Task Login_sends_expected_route_and_header(ServerKind kind, string path, string header, string prefix)
    {
        var handler = new Handler(_ => Fixture("auth"));
        using var http = new MediaServerHttp(handler);
        var result = await Client(kind, http).LoginAsync(new(kind, Address, "id", "NAS", "12.4"), "Reader", "password", TestContext.Current.CancellationToken);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(path, request.Uri.AbsolutePath);
        Assert.Equal("POST", request.Method);
        Assert.StartsWith(prefix + " Client=\"CineGloss\"", request.Headers[header]);
        Assert.Contains("Device%20", request.Headers[header]);
        Assert.Contains("\"Pw\":\"password\"", request.Body);
        Assert.Equal("test-token", result.AccessToken);
        Assert.Equal("u", result.UserId);
    }

    [Theory]
    [InlineData(ServerKind.Jellyfin, "/Items?userId=u")]
    [InlineData(ServerKind.Emby, "/emby/Users/u/Items?ParentId=lib")]
    public async Task Items_use_expected_route_and_map_fields(ServerKind kind, string prefix)
    {
        var handler = new Handler(_ => Fixture("items-episodes"));
        using var http = new MediaServerHttp(handler);
        var client = Client(kind, http);
        var connection = Connection(kind);
        var result = await client.GetItemsAsync(connection, new("lib", ServerItemType.Episode, 0, 500), TestContext.Current.CancellationToken);
        var item = Assert.Single(result.Items);
        Assert.StartsWith(prefix, Assert.Single(handler.Requests).Uri.PathAndQuery);
        Assert.Equal(145, item.TmdbId);
        Assert.Equal(2, item.SeasonNumber);
        Assert.Equal(3, item.EpisodeNumber);
        Assert.True(Assert.Single(item.MediaSource!.Streams).IsExternal);
        Assert.Equal(TimeSpan.FromMinutes(1).Ticks, item.UserData!.PlaybackPositionTicks);
        Assert.DoesNotContain(connection.AccessToken, client.StreamUri(connection, "id", "source").AbsoluteUri);
        Assert.All(log.Fields, line => { Assert.DoesNotContain(Address, line); Assert.DoesNotContain(connection.AccessToken, line); });
    }

    [Fact]
    public async Task Libraries_keep_movies_and_tvshows_only()
    {
        var handler = new Handler(request => Fixture(request.RequestUri!.AbsolutePath == "/UserViews" ? "views" : "items-movies"));
        using var http = new MediaServerHttp(handler);
        var items = await Client(ServerKind.Jellyfin, http).GetLibrariesAsync(Connection(ServerKind.Jellyfin), TestContext.Current.CancellationToken);
        Assert.Equal([MediaKind.Movie, MediaKind.Tv], items.Select(item => item.Kind));
        Assert.All(items, item => Assert.True(item.IsSelected));
        Assert.All(handler.Requests.Skip(1), request => Assert.Contains("limit=0", request.Uri.Query));
    }

    [Fact]
    public async Task Login_403_is_locked_out()
    {
        using var http = new MediaServerHttp(new Handler(_ => new(HttpStatusCode.Forbidden)));
        var client = Client(ServerKind.Emby, http);
        var ct = TestContext.Current.CancellationToken;
        Assert.Equal(MediaServerError.LockedOut, (await Assert.ThrowsAsync<MediaServerException>(
            () => client.LoginAsync(new(ServerKind.Emby, Address, "id", "NAS", "4.10"), "Reader", "wrong", ct))).Error);
        Assert.Equal(MediaServerError.Failed, (await Assert.ThrowsAsync<MediaServerException>(
            () => client.GetLibrariesAsync(Connection(ServerKind.Emby), ct))).Error);
    }

    [Fact]
    public async Task Maps_thumb_tag()
    {
        using var http = new MediaServerHttp(new Handler(_ => new(HttpStatusCode.OK)
        {
            Content = new StringContent("""
                {"Items":[{"Id":"movie","Type":"Movie","ImageTags":{"Primary":"poster","Thumb":"thumb"},
                "BackdropImageTags":["first","second"]}],"TotalRecordCount":1}
                """, Encoding.UTF8, "application/json")
        }));
        var page = await Client(ServerKind.Jellyfin, http).GetItemsAsync(Connection(ServerKind.Jellyfin),
            new("lib", ServerItemType.Movie, 0, 500), TestContext.Current.CancellationToken);
        var tags = Assert.Single(page.Items).Images;
        Assert.Equal("thumb", tags.Thumb);
        Assert.Equal("first", tags.Backdrop);
    }

    [Fact]
    public async Task Unauthorized_distinguishes_login_from_authenticated_requests()
    {
        using var http = new MediaServerHttp(new Handler(_ => new(HttpStatusCode.Unauthorized)));
        var client = Client(ServerKind.Jellyfin, http);
        var ct = TestContext.Current.CancellationToken;
        Assert.Equal(MediaServerError.Unauthorized, (await Assert.ThrowsAsync<MediaServerException>(
            () => client.GetItemsAsync(Connection(ServerKind.Jellyfin), new("lib", ServerItemType.Movie, 0, 500), ct))).Error);
        Assert.Equal(MediaServerError.BadCredentials, (await Assert.ThrowsAsync<MediaServerException>(
            () => client.LoginAsync(new(ServerKind.Jellyfin, Address, "id", "NAS", "12.4"), "Reader", "wrong", ct))).Error);
    }

    [Theory]
    [InlineData(ServerKind.Jellyfin, "jellyfin-public-info", "/System/Info/Public")]
    [InlineData(ServerKind.Emby, "emby-public-info", "/emby/System/Info/Public")]
    public async Task Probe_detects_both_types_and_normalizes_bare_host(ServerKind kind, string fixture, string path)
    {
        var handler = new Handler(request => request.RequestUri!.AbsolutePath == path ? Fixture(fixture) : new(HttpStatusCode.NotFound));
        using var http = new MediaServerHttp(handler);
        var result = await new ServerTypeProbe(http, log).ProbeAsync("test.invalid", TestContext.Current.CancellationToken);
        Assert.Equal(kind, result.Kind);
        Assert.Equal(Address, result.Address);
    }

    [Fact]
    public async Task Probe_rejects_old_version()
    {
        using var http = new MediaServerHttp(new Handler(_ => new(HttpStatusCode.OK)
        { Content = new StringContent("""{"Id":"old","ProductName":"Jellyfin Server","Version":"10.8.0"}""", Encoding.UTF8, "application/json") }));
        var error = await Assert.ThrowsAsync<MediaServerException>(() => new ServerTypeProbe(http, log).ProbeAsync(Address, TestContext.Current.CancellationToken));
        Assert.Equal(MediaServerError.TooOld, error.Error);
    }

    [Fact]
    public void Parse_reply_reads_address_id_name()
    {
        var reply = UdpServerDiscovery.ParseReply("""{"Address":"http://10.0.0.1:8096","Id":"s1","Name":"NAS"}"""u8.ToArray(), ServerKind.Emby);
        Assert.Equal(new DiscoveredServer(ServerKind.Emby, "s1", "NAS", "http://10.0.0.1:8096"), reply);
        Assert.Null(UdpServerDiscovery.ParseReply("garbage"u8.ToArray(), ServerKind.Jellyfin));
    }

    private IMediaServerClient Client(ServerKind kind, MediaServerHttp http) => kind == ServerKind.Jellyfin
        ? new JellyfinClient(http, Options, log) : new EmbyClient(http, Options, log);
    private static ServerConnection Connection(ServerKind kind) => new(kind, Address, "u", "secret-token");

    private static HttpResponseMessage Fixture(string name) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MediaServers", "Fixtures", name + ".json")), Encoding.UTF8, "application/json")
    };

    private sealed class RecordingLog : IAppLog
    {
        public List<string> Fields { get; } = [];
        public void Write(string eventName, string fields) => Fields.Add(fields);
    }

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<(Uri Uri, string Method, Dictionary<string, string> Headers, string? Body)> Requests { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((request.RequestUri!, request.Method.Method, request.Headers.ToDictionary(pair => pair.Key, pair => string.Join(",", pair.Value)),
                request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken)));
            return respond(request);
        }
    }
}
