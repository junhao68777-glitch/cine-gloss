using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;

namespace CineGloss.Presentation.Playback;

public abstract record LaunchResult
{
    public sealed record Ready(PlayerSession Session) : LaunchResult;
    public sealed record MissingFile : LaunchResult;
}

public sealed class PlaybackLauncher(IVideoSourceFactory sources, IMediaItemRepository items, IWatchHistoryRepository history)
{
    public LaunchResult Prepare(string path, bool fromStart = false)
    {
        if (sources.TryCreate(path) is not { } source)
            return new LaunchResult.MissingFile();
        var item = items.GetOrAdd(source.Identity);
        var start = fromStart ? (TimeSpan?)null : ResumePolicy.GetStartPosition(history.Find(item.Id));
        return new LaunchResult.Ready(new PlayerSession(item.Id, item.Title, source, start));
    }
}
