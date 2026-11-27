using CineGloss.Core.Playback;

namespace CineGloss.Infrastructure.Playback;

public sealed class LocalFileVideoSourceFactory : IVideoSourceFactory
{
    public IVideoSource? TryCreate(string path)
    {
        return File.Exists(path) ? new LocalFileVideoSource(path) : null;
    }
}
