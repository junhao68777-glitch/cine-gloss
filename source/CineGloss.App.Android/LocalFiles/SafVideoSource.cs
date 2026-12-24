using CineGloss.Core.Library;
using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Playback;

namespace CineGloss.App.Android.LocalFiles;

internal sealed class SafVideoSource(string playbackUri, VideoIdentity identity, Func<CancellationToken, ValueTask<Stream>> openRead)
    : IVideoSource
{
    public string PlaybackUri { get; } = playbackUri;
    public VideoIdentity Identity { get; } = identity;
    public ValueTask<Stream> OpenReadAsync(CancellationToken ct) => openRead(ct);
}

internal sealed class SafVideoSourceFactory(SafLocalFileAccess files, LocalFileVideoSourceFactory fallback) : IVideoSourceFactory
{
    public IVideoSource? TryCreate(string path)
    {
        if (!LocalFilePath.TryParse(path, out _, out _))
            return fallback.TryCreate(path);

        var uri = files.ResolveUri(path);
        var info = files.Find(path);
        if (uri is null || info is null)
            return null;

        var identity = new VideoIdentity(path, info.Size, info.LastWriteTimeUtc);
        return new SafVideoSource(uri.ToString()!, identity, ct =>
        {
            ct.ThrowIfCancellationRequested();
            return ValueTask.FromResult(files.OpenRead(path));
        });
    }
}
