using CineGloss.Core.MediaServers;

namespace CineGloss.Infrastructure.MediaServers.Http;

public sealed class MediaServerClients(JellyfinClient jellyfin, EmbyClient emby) : IMediaServerClients
{
    public IMediaServerClient Get(ServerKind kind) => kind switch
    {
        ServerKind.Jellyfin => jellyfin,
        ServerKind.Emby => emby,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}
