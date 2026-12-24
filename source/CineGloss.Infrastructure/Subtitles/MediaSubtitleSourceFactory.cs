using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Infrastructure.MediaServers;

namespace CineGloss.Infrastructure.Subtitles;

public sealed class MediaSubtitleSourceFactory(
    string cacheDirectory,
    ILocalFileAccess files,
    AddedSubtitles? addedSubtitles = null) : ISubtitleSourceFactory
{
    public ISubtitleSource Create(IVideoSource video, string? mediaId = null) => video is ServerVideoSource server
        ? new ServerSubtitleSource(server, cacheDirectory)
        : new LocalSubtitleSource(video, files, addedSubtitles, mediaId);
}
