using CineGloss.Core.Playback;

namespace CineGloss.Infrastructure.Playback;

public sealed class LocalFileVideoSource(string path) : IVideoSource
{
    public string PlaybackUri { get; } = Path.GetFullPath(path);

    public VideoIdentity Identity
    {
        get
        {
            var file = new FileInfo(PlaybackUri);
            return new(file.FullName, file.Length, file.LastWriteTimeUtc);
        }
    }

    public ValueTask<Stream> OpenReadAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return ValueTask.FromResult<Stream>(new FileStream(
            PlaybackUri, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 4096, useAsync: true));
    }
}
