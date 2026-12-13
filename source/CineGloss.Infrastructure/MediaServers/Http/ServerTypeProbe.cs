using System.Net.Http.Json;
using System.Text.Json;
using CineGloss.Core.Abstractions;
using CineGloss.Core.MediaServers;

namespace CineGloss.Infrastructure.MediaServers.Http;

public sealed class ServerTypeProbe(MediaServerHttp http, IAppLog log) : IServerProbe
{
    public Task<IReadOnlyList<DiscoveredServer>> DiscoverAsync(TimeSpan window, CancellationToken ct) =>
        UdpServerDiscovery.DiscoverAsync(window, ct);

    public async Task<ServerEndpoint> ProbeAsync(string address, CancellationToken ct)
    {
        var normalized = NormalizeAddress(address);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            var root = await ReadAsync(normalized, "/System/Info/Public", ServerKind.Jellyfin, timeout.Token).ConfigureAwait(false);
            if (root?.ProductName?.Contains("Jellyfin", StringComparison.OrdinalIgnoreCase) == true)
                return Endpoint(normalized, root, ServerKind.Jellyfin, new(10, 9));

            var emby = await ReadAsync(normalized, "/emby/System/Info/Public", ServerKind.Emby, timeout.Token).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(emby?.Id) && !string.IsNullOrWhiteSpace(emby.Version))
                return Endpoint(normalized, emby, ServerKind.Emby, new(4, 8));
            throw new MediaServerException(MediaServerError.NotMediaServer);
        }
        catch (HttpRequestException)
        {
            throw new MediaServerException(MediaServerError.Unreachable);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new MediaServerException(MediaServerError.Unreachable);
        }
    }

    internal static string NormalizeAddress(string address)
    {
        var text = address.Trim().TrimEnd('/');
        if (!text.Contains("://", StringComparison.Ordinal))
        {
            var authority = text.Split('/', 2)[0];
            var insertPort = authority.StartsWith('[') ? authority.EndsWith(']') : !authority.Contains(':');
            if (insertPort)
                text = text.Insert(authority.Length, ":8096");
            text = "http://" + text;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https") || uri.Host.Length == 0
            || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new MediaServerException(MediaServerError.Unreachable);
        var normalized = uri.AbsoluteUri.TrimEnd('/');
        return normalized.EndsWith("/emby", StringComparison.OrdinalIgnoreCase) ? normalized[..^5] : normalized;
    }

    private async Task<PublicInfo?> ReadAsync(string address, string route, ServerKind kind, CancellationToken ct)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var status = 0;
        try
        {
            using var response = await http.Client.GetAsync(address + route, ct).ConfigureAwait(false);
            status = (int)response.StatusCode;
            return response.IsSuccessStatusCode
                ? await response.Content.ReadFromJsonAsync(MediaServerJson.Default.PublicInfo, ct).ConfigureAwait(false) : null;
        }
        catch (JsonException) { return null; }
        finally
        {
            log.Write("mediaserver", FormattableString.Invariant($"{kind} public-info {status} {System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0}"));
        }
    }

    private static ServerEndpoint Endpoint(string address, PublicInfo info, ServerKind kind, Version minimum)
    {
        if (string.IsNullOrWhiteSpace(info.Id) || !Version.TryParse(info.Version?.Split('-', '+')[0], out var version))
            throw new MediaServerException(MediaServerError.NotMediaServer);
        if (version < minimum)
            throw new MediaServerException(MediaServerError.TooOld);
        return new(kind, address, info.Id, info.ServerName ?? kind.ToString(), info.Version!);
    }
}
