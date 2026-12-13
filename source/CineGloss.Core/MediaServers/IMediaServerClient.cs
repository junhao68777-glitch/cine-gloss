namespace CineGloss.Core.MediaServers;

public interface IServerProbe
{
    Task<ServerEndpoint> ProbeAsync(string address, CancellationToken ct);
    Task<IReadOnlyList<DiscoveredServer>> DiscoverAsync(TimeSpan window, CancellationToken ct);
}

public interface IMediaServerClient
{
    ServerKind Kind { get; }
    Task<ServerSession> LoginAsync(ServerEndpoint endpoint, string userName, string password, CancellationToken ct);
    Task LogoutAsync(ServerConnection connection, CancellationToken ct);
    Task<IReadOnlyList<ServerLibrary>> GetLibrariesAsync(ServerConnection connection, CancellationToken ct);
    Task<ServerItemPage> GetItemsAsync(ServerConnection connection, ServerItemQuery query, CancellationToken ct);
    Task<ServerItem?> GetItemAsync(ServerConnection connection, string itemId, CancellationToken ct);
    Task<ServerUserData?> GetUserDataAsync(ServerConnection connection, string itemId, CancellationToken ct);
    Task ReportAsync(ServerConnection connection, PlaybackReport report, CancellationToken ct);
    Task MarkPlayedAsync(ServerConnection connection, string itemId, CancellationToken ct);
    Task PingAsync(ServerConnection connection, CancellationToken ct);
    Uri StreamUri(ServerConnection connection, string itemId, string mediaSourceId);
    Uri SubtitleUri(ServerConnection connection, string itemId, string mediaSourceId, int streamIndex, string format);
    Uri ImageUri(ServerConnection connection, string itemId, string imageType, string tag, int maxWidth);
    IReadOnlyList<KeyValuePair<string, string>> AuthHeaders(ServerConnection connection);
    Task<Stream> DownloadAsync(ServerConnection connection, Uri uri, CancellationToken ct);
}

public interface IMediaServerClients
{
    IMediaServerClient Get(ServerKind kind);
}

public static class MediaServerSecrets
{
    public static string TokenKey(string serverId) => $"CineGloss/mediaserver/{serverId}";
}
