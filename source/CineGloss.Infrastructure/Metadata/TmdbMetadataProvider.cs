using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;

namespace CineGloss.Infrastructure.Metadata;

public sealed class TmdbMetadataProvider : IMetadataProvider, IDisposable
{
    private const string ApiBase = "https://api.themoviedb.org/3/";
    private const string ImageBase = "https://image.tmdb.org/t/p/";
    private const int MaxRateLimitRetries = 3;

    private readonly HttpClient client;
    private readonly ISecretStore secrets;
    private readonly IDelay delay;
    private readonly IAppLog log;

    public TmdbMetadataProvider(HttpMessageHandler handler, ISecretStore secrets, IDelay delay, IAppLog log)
    {
        this.secrets = secrets;
        this.delay = delay;
        this.log = log;
        client = new HttpClient(handler, disposeHandler: true)
        {
            Timeout = TimeSpan.FromSeconds(20)
        };
    }

    public static HttpMessageHandler CreateHandler() => new SocketsHttpHandler
    {
        ConnectTimeout = TimeSpan.FromSeconds(20),
        AutomaticDecompression = DecompressionMethods.All
    };

    public bool IsConfigured => !string.IsNullOrWhiteSpace(secrets.Read(MetadataSecrets.TmdbKey));

    public async Task<IReadOnlyList<MetadataCandidate>> SearchAsync(MediaKind kind, string query, int? year, CancellationToken ct)
    {
        var path = kind == MediaKind.Tv ? "search/tv" : "search/movie";
        var extra = $"query={Uri.EscapeDataString(query)}";
        if (kind == MediaKind.Movie && year is not null)
            extra = string.Create(CultureInfo.InvariantCulture, $"{extra}&year={year.Value}");

        var json = await SendApiAsync("search", path, extra, ct);
        return TmdbJson.ParseSearch(kind, json);
    }

    public async Task<MediaMetadata> GetAsync(MediaKind kind, int tmdbId, CancellationToken ct)
    {
        var path = kind == MediaKind.Tv
            ? string.Create(CultureInfo.InvariantCulture, $"tv/{tmdbId}")
            : string.Create(CultureInfo.InvariantCulture, $"movie/{tmdbId}");
        // Logos: English, Chinese and no-language entries (TmdbJson picks); translations carry the English tagline.
        var append = kind == MediaKind.Tv
            ? "append_to_response=aggregate_credits,images,content_ratings,translations&include_image_language=en,zh,null"
            : "append_to_response=credits,images,release_dates,translations&include_image_language=en,zh,null";
        var json = await SendApiAsync("detail", path, append, ct);
        return TmdbJson.ParseDetail(kind, json);
    }

    public async Task<IReadOnlyList<EpisodeName>> GetSeasonAsync(int tvId, int season, CancellationToken ct)
    {
        var path = string.Create(CultureInfo.InvariantCulture, $"tv/{tvId}/season/{season}");
        var json = await SendApiAsync("season", path, null, ct);
        return TmdbJson.ParseSeason(season, json);
    }

    public async Task DownloadImageAsync(string imagePath, string size, string destinationFile, CancellationToken ct)
    {
        _ = RequireKey();
        var normalizedPath = imagePath.StartsWith('/') ? imagePath : "/" + imagePath;
        var url = $"{ImageBase}{size}{normalizedPath}";
        var fullDest = Path.GetFullPath(destinationFile);
        Directory.CreateDirectory(Path.GetDirectoryName(fullDest)!);
        // Unique per download: two titles can fetch the same person's photo at once.
        var tempFile = string.Create(CultureInfo.InvariantCulture, $"{fullDest}.{Guid.NewGuid():N}.tmp");

        var bytes = await SendWithRetryAsync("image", () => new HttpRequestMessage(HttpMethod.Get, url),
            response => response.Content.ReadAsByteArrayAsync(ct), ct);

        try
        {
            await File.WriteAllBytesAsync(tempFile, bytes, ct);
            File.Move(tempFile, fullDest, overwrite: true);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    public async Task TestAsync(CancellationToken ct)
    {
        _ = await SendApiAsync("auth", "authentication", null, ct);
    }

    private Task<string> SendApiAsync(string category, string relativePath, string? extraQuery, CancellationToken ct)
    {
        var key = RequireKey();
        var isV3 = IsV3ApiKey(key);
        var query = string.IsNullOrEmpty(extraQuery) ? "language=zh-CN" : $"{extraQuery}&language=zh-CN";
        if (isV3)
            query = $"{query}&api_key={Uri.EscapeDataString(key)}";

        var url = $"{ApiBase}{relativePath}?{query}";
        return SendWithRetryAsync(category, () =>
        {
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            if (!isV3)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            return request;
        }, response => response.Content.ReadAsStringAsync(ct), ct);
    }

    private async Task<T> SendWithRetryAsync<T>(
        string category,
        Func<HttpRequestMessage> buildRequest,
        Func<HttpResponseMessage, Task<T>> readContent,
        CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            var watch = Stopwatch.StartNew();
            HttpResponseMessage response;
            try
            {
                using var request = buildRequest();
                response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                watch.Stop();
                log.Write("tmdb", FormattableString.Invariant($"{category} error {watch.ElapsedMilliseconds}"));
                throw new MetadataException(MetadataErrorKind.Network);
            }

            using (response)
            {
                watch.Stop();
                log.Write("tmdb", FormattableString.Invariant($"{category} {(int)response.StatusCode} {watch.ElapsedMilliseconds}"));

                if (response.IsSuccessStatusCode)
                    return await readContent(response);

                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    if (attempt >= MaxRateLimitRetries)
                        throw new MetadataException(MetadataErrorKind.RateLimited);
                    var wait = ParseRetryAfter(response);
                    await delay.DelayAsync(wait, ct);
                    continue;
                }

                throw response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new MetadataException(MetadataErrorKind.Unauthorized),
                    HttpStatusCode.NotFound => new MetadataException(MetadataErrorKind.NotFound),
                    _ => new MetadataException(MetadataErrorKind.Server)
                };
            }
        }
    }

    private string RequireKey()
    {
        var key = secrets.Read(MetadataSecrets.TmdbKey)?.Trim();
        if (string.IsNullOrEmpty(key))
            throw new InvalidOperationException("TMDB key is not configured.");
        return key;
    }

    private static bool IsV3ApiKey(string key) =>
        key.Length == 32 && key.All(Uri.IsHexDigit);

    private static TimeSpan ParseRetryAfter(HttpResponseMessage response)
    {
        if (response.Headers.RetryAfter?.Delta is { TotalSeconds: > 0 } delta)
            return delta;
        if (response.Headers.TryGetValues("Retry-After", out var values) &&
            int.TryParse(values.FirstOrDefault(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds) &&
            seconds > 0)
            return TimeSpan.FromSeconds(seconds);
        return TimeSpan.FromSeconds(1);
    }

    public void Dispose() => client.Dispose();
}
