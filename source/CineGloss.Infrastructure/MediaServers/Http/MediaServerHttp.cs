using System.Net;

namespace CineGloss.Infrastructure.MediaServers.Http;

public sealed class MediaServerHttp : IDisposable
{
    public MediaServerHttp() : this(new SocketsHttpHandler
    {
        ConnectTimeout = TimeSpan.FromSeconds(10),
        AutomaticDecompression = DecompressionMethods.All,
        AllowAutoRedirect = false
    }) { }

    public MediaServerHttp(HttpMessageHandler handler) => Client = new(handler)
    {
        Timeout = TimeSpan.FromSeconds(30)
    };

    public HttpClient Client { get; }
    public void Dispose() => Client.Dispose();
}
