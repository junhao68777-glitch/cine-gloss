namespace CineGloss.Core.Playback;

public sealed record VideoParams(int Width, int Height, string? Primaries, string? Gamma);

public sealed record PlaybackState(
    TimeSpan Position, TimeSpan? Duration, bool IsPaused, double Speed, double Volume,
    IReadOnlyList<MediaTrack> Tracks, string? SelectedAudioTrackId,
    bool IsLoaded, bool HasStarted, bool IsEnded, VideoParams? Video)
{
    public static PlaybackState Initial { get; } = new(
        TimeSpan.Zero, null, false, 1, 100, [], null, false, false, false, null);
}
