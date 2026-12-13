using CineGloss.Core.Abstractions;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;
using CineGloss.Infrastructure.MediaServers.Http;
using CineGloss.Infrastructure.Playback;

namespace CineGloss.Infrastructure.MediaServers;

public sealed class MediaVideoSourceFactory(LocalFileVideoSourceFactory local, IMediaServerRepository servers,
    MediaServerStates states, IMediaServerClients clients, ISecretStore secrets, MediaServerHttp http) : IVideoSourceFactory
{
    public IVideoSource? TryCreate(string path)
    {
        if (!ServerItemPath.TryParse(path, out _, out _))
            return local.TryCreate(path);
        if (servers.FindMedia(path) is not { } media || states.Find(media.ServerRowId)?.State != ServerState.Online
            || servers.Find(media.ServerRowId) is not { } server)
            return null;
        var token = secrets.Read(MediaServerSecrets.TokenKey(server.ServerId));
        if (string.IsNullOrEmpty(token))
            return null;
        var connection = new ServerConnection(server.Kind, server.Address, server.UserId, token);
        return new ServerVideoSource(path, media, connection, clients.Get(server.Kind), http.Client);
    }
}
