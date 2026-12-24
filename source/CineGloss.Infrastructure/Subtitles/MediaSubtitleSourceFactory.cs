using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Infrastructure.MediaServers;

namespace CineGloss.Infrastructure.Subtitles;

public sealed class MediaSubtitleSourceFactory(string cacheDirectory, ILocalFileAccess files) : ISubtitleSourceFactory
{
    public ISubtitleSource Create(IVideoSource video) => video is ServerVideoSource server
        ? new ServerSubtitleSource(server, cacheDirectory) : new LocalSubtitleSource(video, files);
}
