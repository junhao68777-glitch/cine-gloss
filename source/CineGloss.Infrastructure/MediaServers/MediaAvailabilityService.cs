using CineGloss.Core.MediaServers;

namespace CineGloss.Infrastructure.MediaServers;

public sealed class MediaAvailabilityService(IMediaServerRepository servers, MediaServerStates states,
    Func<string, AvailabilityKind> localAvailability) : IMediaAvailability
{
    public MediaAvailability Check(string path)
    {
        if (!ServerItemPath.TryParse(path, out _, out _))
        {
            var kind = localAvailability(path);
            return kind == AvailabilityKind.Available ? MediaAvailability.Available : new(kind);
        }
        if (servers.FindMedia(path) is not { } media || states.Find(media.ServerRowId) is not { } status)
            return new(AvailabilityKind.MissingFile);
        return status.State switch
        {
            ServerState.Offline => new(AvailabilityKind.ServerOffline, status.Name),
            ServerState.Expired => new(AvailabilityKind.ServerExpired, status.Name),
            _ => MediaAvailability.Available
        };
    }
}
