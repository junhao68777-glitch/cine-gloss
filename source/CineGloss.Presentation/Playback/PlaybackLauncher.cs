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
    public LaunchResult Prepare(string path)
    {
        if (sources.TryCreate(path) is not { } source)
            return new LaunchResult.MissingFile();
        var item = items.GetOrAdd(source.Identity);
        return new LaunchResult.Ready(new PlayerSession(item.Id, item.Title, source,
            ResumePolicy.GetStartPosition(history.Find(item.Id))));
    }
}
