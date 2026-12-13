using CineGloss.Core.Abstractions;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;

namespace CineGloss.Presentation.Playback;

public abstract record LaunchResult
{
    public sealed record Ready(PlayerSession Session) : LaunchResult;
    public sealed record MissingFile : LaunchResult;
    public sealed record Unavailable(MediaAvailability Availability) : LaunchResult;
}

public sealed class PlaybackLauncher(IVideoSourceFactory sources, IMediaItemRepository items, IWatchHistoryRepository history,
    IMediaAvailability? availability = null)
{
    public LaunchResult Prepare(string path, bool fromStart = false)
    {
        if (availability?.Check(path) is { Kind: not AvailabilityKind.Available } status)
            return status.Kind == AvailabilityKind.MissingFile ? new LaunchResult.MissingFile() : new LaunchResult.Unavailable(status);
        if (sources.TryCreate(path) is not { } source)
            return new LaunchResult.MissingFile();
        var item = items.GetOrAdd(source.Identity);
        var start = fromStart ? (TimeSpan?)null : ResumePolicy.GetStartPosition(history.Find(item.Id));
        return new LaunchResult.Ready(new PlayerSession(item.Id, item.Title, source, start));
    }
}
