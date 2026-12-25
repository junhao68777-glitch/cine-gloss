using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Updates;

namespace CineGloss.Infrastructure.Updates;

/// <summary>The public release list of this repository, read without a token or any device information.</summary>
public sealed class GitHubReleaseFeed : IReleaseFeed, IDisposable
{
    private const string Url = "https://api.github.com/repos/junhao68777-glitch/cine-gloss/releases?per_page=100";

    private readonly HttpClient client;

    public GitHubReleaseFeed(HttpMessageHandler handler)
    {
        client = new HttpClient(handler, disposeHandler: true) { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("CineGloss-Android");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
    }

    public static HttpMessageHandler CreateHandler() => new SocketsHttpHandler
    {
        ConnectTimeout = TimeSpan.FromSeconds(20),
        AutomaticDecompression = DecompressionMethods.All
    };

    public async Task<IReadOnlyList<ReleaseInfo>> GetAsync(CancellationToken ct)
    {
        var json = await client.GetByteArrayAsync(Url, ct).ConfigureAwait(false);
        var releases = JsonSerializer.Deserialize<List<Release>>(json) ?? throw new JsonException("The release list is empty.");
        return releases.Select(release => new ReleaseInfo(
            release.Tag ?? string.Empty,
            release.Draft,
            release.Prerelease,
            (release.Assets ?? []).Select(asset => new ReleaseAsset(asset.Name ?? string.Empty, asset.DownloadUrl ?? string.Empty))
                .ToArray())).ToArray();
    }

    public void Dispose() => client.Dispose();

    private sealed record Release(
        [property: JsonPropertyName("tag_name")] string? Tag,
        [property: JsonPropertyName("draft")] bool Draft,
        [property: JsonPropertyName("prerelease")] bool Prerelease,
        [property: JsonPropertyName("assets")] List<Asset>? Assets);

    private sealed record Asset(
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("browser_download_url")] string? DownloadUrl);
}
