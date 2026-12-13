using CineGloss.Core.MediaServers;

namespace CineGloss.Infrastructure.MediaServers;

public sealed class MediaAvailabilityService(IMediaServerRepository servers, MediaServerStates states,
    Func<string, bool> fileExists) : IMediaAvailability
{
    public MediaAvailability Check(string path)
    {
        if (!ServerItemPath.TryParse(path, out _, out _))
            return fileExists(path) ? MediaAvailability.Available : new(AvailabilityKind.MissingFile);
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
