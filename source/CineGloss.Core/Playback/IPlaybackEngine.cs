namespace CineGloss.Core.Playback;

public interface IPlaybackEngine : IAsyncDisposable
{
    ValueTask OpenAsync(IVideoSource source, TimeSpan? startAt, CancellationToken ct);
    void SetPaused(bool paused);
    void Seek(TimeSpan position);
    void SetSpeed(double speed);
    void SetVolume(double volume);
    void SelectAudioTrack(string id);
    void SetEngineSubtitle(string? trackId, bool visible);
    void AddSubtitleFile(string path);
    void SetLoop(TimeSpan? start, TimeSpan? end);
    IObservable<PlaybackState> State { get; }
}
