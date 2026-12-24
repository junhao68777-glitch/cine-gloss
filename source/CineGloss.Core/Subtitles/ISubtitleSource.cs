using CineGloss.Core.Playback;

namespace CineGloss.Core.Subtitles;

public sealed record SubtitleReadResult(
    IReadOnlyDictionary<string, IReadOnlyList<Cue>> Cues,
    IReadOnlyDictionary<string, string> Failures,
    string Method);

public interface ISubtitleSource
{
    ValueTask<IReadOnlyList<SubtitleTrack>> ListTracksAsync(CancellationToken ct);
    ValueTask<SubtitleReadResult> ReadCuesAsync(IReadOnlyCollection<string> trackIds, IProgress<double>? progress,
        CancellationToken ct);
}

public interface ISubtitleSourceFactory
{
    ISubtitleSource Create(IVideoSource video, string? mediaId = null);
}
