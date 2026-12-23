using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;

namespace CineGloss.Infrastructure.MediaServers.Http;

public sealed record MediaBrowserClientOptions(string DeviceName, string Version, Func<string> DeviceId);

public abstract class MediaBrowserClient(MediaServerHttp http, MediaBrowserClientOptions options, IAppLog log) : IMediaServerClient
{
    private const string Fields = "ProviderIds,Overview,Genres,DateCreated,MediaSources,Taglines,People,OriginalTitle";
    private static readonly MediaServerJson Json = MediaServerJson.Default;
    public abstract ServerKind Kind { get; }
    protected abstract string ViewsRoute(string userId);
    protected abstract string ItemsRoute(string userId, string libraryId, ServerItemType type, int start, int limit);
    protected abstract string ItemRoute(string userId, string itemId);
    protected abstract string PlayedRoute(string userId, string itemId);
    protected virtual string Prefix => "";
    protected virtual string AuthName => "Authorization";
    protected virtual string AuthScheme => "MediaBrowser";

    public IReadOnlyList<KeyValuePair<string, string>> AuthHeaders(ServerConnection connection) => Headers(connection.AccessToken);

    private IReadOnlyList<KeyValuePair<string, string>> Headers(string? token)
    {
        var device = Escape(options.DeviceName);
        var authorization = $"{AuthScheme} Client=\"CineGloss\", Device=\"{device}\", DeviceId=\"{Escape(options.DeviceId())}\", Version=\"{Escape(options.Version)}\"";
        if (token is null)
            return [new(AuthName, authorization)];
        return Kind == ServerKind.Jellyfin
            ? [new(AuthName, $"{authorization}, Token=\"{Escape(token)}\"")]
            : [new(AuthName, authorization), new("X-Emby-Token", token)];
    }

    public async Task<ServerSession> LoginAsync(ServerEndpoint endpoint, string userName, string password, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, BuildUri(endpoint.Address, "/Users/AuthenticateByName"))
        {
            Content = JsonContent.Create(new Credentials(userName, password), Json.Credentials)
        };
        using var response = await SendAsync(request, Headers(null), "login", ct).ConfigureAwait(false);
        var result = await ReadAsync(response, Json.AuthResult, ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(result?.AccessToken) || string.IsNullOrWhiteSpace(result.User?.Id))
            throw new MediaServerException(MediaServerError.Failed);
        return new(endpoint, result.User.Id, result.User.Name ?? userName, result.AccessToken);
    }

    public Task LogoutAsync(ServerConnection c, CancellationToken ct) => PostAsync(c, "/Sessions/Logout", "logout", ct);

    public async Task<IReadOnlyList<ServerLibrary>> GetLibrariesAsync(ServerConnection c, CancellationToken ct)
    {
        var list = await GetAsync(c, ViewsRoute(Escape(c.UserId)), "libraries", Json.ItemList, ct).ConfigureAwait(false);
        var libraries = new List<ServerLibrary>();
        foreach (var item in list?.Items ?? [])
        {
            if (item.Id is null || item.CollectionType is not ("movies" or "tvshows"))
                continue;
            var movie = item.CollectionType == "movies";
            var count = await GetItemsAsync(c, new(item.Id, movie ? ServerItemType.Movie : ServerItemType.Series, 0, 0), ct).ConfigureAwait(false);
            libraries.Add(new(item.Id, item.Name ?? item.Id, movie ? MediaKind.Movie : MediaKind.Tv, count.TotalCount, true));
        }
        return libraries;
    }

    public async Task<ServerItemPage> GetItemsAsync(ServerConnection c, ServerItemQuery query, CancellationToken ct)
    {
        var route = ItemsRoute(Escape(c.UserId), Escape(query.LibraryId), query.Type, query.StartIndex, query.Limit);
        var list = await GetAsync(c, route, "items", Json.ItemList, ct).ConfigureAwait(false)
            ?? throw new MediaServerException(MediaServerError.Failed);
        var items = (list.Items ?? []).Select(MapItem).OfType<ServerItem>().ToArray();
        return new(items, list.TotalRecordCount);
    }

    public async Task<ServerItem?> GetItemAsync(ServerConnection c, string itemId, CancellationToken ct)
    {
        var item = await GetAsync(c, ItemRoute(Escape(c.UserId), Escape(itemId)), "item", Json.ItemDto, ct).ConfigureAwait(false);
        return item is null ? null : MapItem(item);
    }

    public virtual async Task<ServerUserData?> GetUserDataAsync(ServerConnection c, string itemId, CancellationToken ct) =>
        (await GetItemAsync(c, itemId, ct).ConfigureAwait(false))?.UserData;

    public Task MarkPlayedAsync(ServerConnection c, string itemId, CancellationToken ct) =>
        PostAsync(c, PlayedRoute(Escape(c.UserId), Escape(itemId)), "played", ct);

    public async Task PingAsync(ServerConnection c, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, BuildUri(c.Address, "/System/Info/Public"));
        using var response = await SendAsync(request, AuthHeaders(c), "ping", ct).ConfigureAwait(false);
    }

    public Task ReportAsync(ServerConnection c, PlaybackReport report, CancellationToken ct)
    {
        var (route, operation) = report.Event switch
        {
            PlaybackEvent.Progress => ("/Sessions/Playing/Progress", "playing.progress"),
            PlaybackEvent.Stopped => ("/Sessions/Playing/Stopped", "playing.stopped"),
            _ => ("/Sessions/Playing", "playing.started")
        };
        var body = new PlayingBody(report.ItemId, report.MediaSourceId, report.PositionTicks, report.IsPaused,
            "DirectPlay", report.PlaySessionId, true);
        return PostAsync(c, route, operation, ct, JsonContent.Create(body, Json.PlayingBody));
    }

    public Uri StreamUri(ServerConnection c, string itemId, string mediaSourceId) =>
        BuildUri(c.Address, $"/Videos/{Escape(itemId)}/stream?static=true&mediaSourceId={Escape(mediaSourceId)}");

    public Uri SubtitleUri(ServerConnection c, string itemId, string mediaSourceId, int streamIndex, string format) =>
        BuildUri(c.Address, FormattableString.Invariant($"/Videos/{Escape(itemId)}/{Escape(mediaSourceId)}/Subtitles/{streamIndex}/Stream.{Escape(format)}"));

    public Uri ImageUri(ServerConnection c, string itemId, string imageType, string tag, int maxWidth) =>
        BuildUri(c.Address, FormattableString.Invariant($"/Items/{Escape(itemId)}/Images/{Escape(imageType)}{(imageType == "Backdrop" ? "/0" : "")}?tag={Escape(tag)}&maxWidth={maxWidth}"));

    public async Task<Stream> DownloadAsync(ServerConnection c, Uri uri, CancellationToken ct)
    {
        // Credentials are scoped to the configured server, even if a caller passes the wrong URI.
        if (!new Uri(c.Address, UriKind.Absolute).GetLeftPart(UriPartial.Authority).Equals(uri.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase))
            throw new MediaServerException(MediaServerError.Failed);
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        var response = await SendAsync(request, AuthHeaders(c), "download", ct, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
        try
        {
            return new DownloadStream(await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false), response);
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    protected Uri BuildUri(string address, string route) => new(address.TrimEnd('/') + Prefix + route, UriKind.Absolute);
    protected static string Escape(string value) => Uri.EscapeDataString(value);
    protected static string FieldsQuery => Fields;

    protected async Task<T?> GetAsync<T>(ServerConnection c, string route, string operation, JsonTypeInfo<T> type, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, BuildUri(c.Address, route));
        using var response = await SendAsync(request, AuthHeaders(c), operation, ct).ConfigureAwait(false);
        return await ReadAsync(response, type, ct).ConfigureAwait(false);
    }

    private async Task PostAsync(ServerConnection c, string route, string operation, CancellationToken ct, HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, BuildUri(c.Address, route)) { Content = content };
        using var response = await SendAsync(request, AuthHeaders(c), operation, ct).ConfigureAwait(false);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, IReadOnlyList<KeyValuePair<string, string>> headers,
        string operation, CancellationToken ct, HttpCompletionOption completion = HttpCompletionOption.ResponseContentRead)
    {
        var started = Stopwatch.GetTimestamp();
        var status = 0;
        try
        {
            foreach (var (key, value) in headers)
                request.Headers.TryAddWithoutValidation(key, value);
            var response = await http.Client.SendAsync(request, completion, ct).ConfigureAwait(false);
            status = (int)response.StatusCode;
            if (response.IsSuccessStatusCode)
                return response;
            response.Dispose();
            throw new MediaServerException(response.StatusCode switch
            {
                HttpStatusCode.Forbidden when operation == "login" => MediaServerError.LockedOut,
                HttpStatusCode.Unauthorized when operation == "login" => MediaServerError.BadCredentials,
                HttpStatusCode.Unauthorized => MediaServerError.Unauthorized,
                _ => MediaServerError.Failed
            });
        }
        catch (HttpRequestException)
        {
            throw new MediaServerException(MediaServerError.Unreachable);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new MediaServerException(MediaServerError.Unreachable);
        }
        finally
        {
            log.Write("mediaserver", FormattableString.Invariant($"{Kind} {operation} {status} {Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0}"));
        }
    }

    private static async Task<T?> ReadAsync<T>(HttpResponseMessage response, JsonTypeInfo<T> type, CancellationToken ct)
    {
        try { return await response.Content.ReadFromJsonAsync(type, ct).ConfigureAwait(false); }
        catch (JsonException) { throw new MediaServerException(MediaServerError.Failed); }
    }

    internal static ServerUserData? MapUserData(UserDataDto? data) => data is null ? null
        : new(data.PlaybackPositionTicks, data.Played, data.LastPlayedDate);

    private static ServerItem? MapItem(ItemDto item)
    {
        if (item.Id is null || !Enum.TryParse<ServerItemType>(item.Type, true, out var type) || !Enum.IsDefined(type))
            return null;
        return new(item.Id, type, item.Name ?? item.Id)
        {
            OriginalTitle = item.OriginalTitle,
            Overview = item.Overview,
            ProductionYear = item.ProductionYear,
            PremiereDate = item.PremiereDate,
            CommunityRating = item.CommunityRating,
            Genres = item.Genres ?? [],
            Tagline = item.Taglines?.FirstOrDefault(),
            RunTimeTicks = item.RunTimeTicks,
            TmdbId = int.TryParse(Tag(item.ProviderIds, "Tmdb"), NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null,
            SeriesId = item.SeriesId,
            SeriesName = item.SeriesName,
            SeasonNumber = item.ParentIndexNumber,
            EpisodeNumber = item.IndexNumber,
            DateCreated = item.DateCreated,
            Cast = (item.People ?? []).Where(p => p.Type == "Actor").Select(p => p.Name).OfType<string>().Take(10).ToArray(),
            Images = new(Tag(item.ImageTags, "Primary"), item.BackdropImageTags?.FirstOrDefault(), Tag(item.ImageTags, "Logo"))
            {
                Thumb = Tag(item.ImageTags, "Thumb")
            },
            MediaSource = item.MediaSources?.FirstOrDefault() is { } source ? MapSource(item.Id, source) : null,
            UserData = MapUserData(item.UserData)
        };
    }

    private static ServerMediaSource MapSource(string id, SourceDto source) => new(source.Id ?? id, source.Container, source.Size,
        (source.MediaStreams ?? []).Select(s => new ServerMediaStream(s.Index, s.Type ?? "", s.Codec, s.Language,
            s.DisplayTitle ?? s.Title, s.IsExternal, s.IsForced, s.Width, s.Height, s.VideoRange, s.VideoRangeType, s.Channels, s.Path)).ToArray());

    private static string? Tag(Dictionary<string, string>? tags, string name) =>
        tags?.FirstOrDefault(entry => entry.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;

    private sealed class DownloadStream(Stream stream, HttpResponseMessage response) : Stream
    {
        public override bool CanRead => stream.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => stream.Read(buffer, offset, count);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => stream.ReadAsync(buffer, cancellationToken);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
        protected override void Dispose(bool disposing)
        {
            if (disposing)
                response.Dispose();
            base.Dispose(disposing);
        }
    }
}
