using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;

namespace CineGloss.Infrastructure.MediaServers;

public sealed class ServerVideoSource(string path, ServerMediaRef media, ServerConnection connection,
    IMediaServerClient client, HttpMessageInvoker http) : IVideoSource
{
    public ServerMediaRef Media { get; } = media;
    public ServerConnection Connection { get; } = connection;
    public IMediaServerClient Client { get; } = client;
    public string PlaybackUri => Client.StreamUri(Connection, Media.ItemId, Media.MediaSourceId).AbsoluteUri;
    public IReadOnlyList<KeyValuePair<string, string>> HttpHeaders => Client.AuthHeaders(Connection);
    public VideoIdentity Identity { get; } = new(path, media.Size, media.Created);
    public ValueTask<Stream> OpenReadAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (Media.Size <= 0)
            throw new IOException("Server file size is unavailable.");
        return ValueTask.FromResult<Stream>(new HttpRangeStream(http, new Uri(PlaybackUri), HttpHeaders, Media.Size, lifetime: ct));
    }
}
