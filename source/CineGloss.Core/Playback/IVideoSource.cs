namespace CineGloss.Core.Playback;

public sealed record VideoIdentity(string Path, long Size, DateTimeOffset LastWriteTimeUtc);

public interface IVideoSource
{
    string PlaybackUri { get; }
    IReadOnlyList<KeyValuePair<string, string>> HttpHeaders => [];
    ValueTask<Stream> OpenReadAsync(CancellationToken ct);
    VideoIdentity Identity { get; }
}

public interface IVideoSourceFactory
{
    IVideoSource? TryCreate(string path);
}
