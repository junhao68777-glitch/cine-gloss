using CineGloss.Core.Playback;

namespace CineGloss.Presentation.Tests.Fakes;

internal sealed class FakePlaybackEngine : IPlaybackEngine, IObservable<PlaybackState>
{
    private IObserver<PlaybackState>? observer;
    private PlaybackState current = PlaybackState.Initial;
    public List<(string Method, object Value)> Calls { get; } = [];
    public IObservable<PlaybackState> State => this;
    public ValueTask OpenAsync(IVideoSource source, TimeSpan? startAt, CancellationToken ct) => ValueTask.CompletedTask;
    public void SetPaused(bool paused) => Calls.Add((nameof(SetPaused), paused));
    public void Seek(TimeSpan position) => Calls.Add((nameof(Seek), position));
    public void SetSpeed(double speed) => Calls.Add((nameof(SetSpeed), speed));
    public void SetVolume(double volume) => Calls.Add((nameof(SetVolume), volume));
    public void SelectAudioTrack(string id) => Calls.Add((nameof(SelectAudioTrack), id));
    public void SetEngineSubtitle(string? trackId, bool visible) => Calls.Add((nameof(SetEngineSubtitle), (trackId, visible)));
    public void AddSubtitleFile(string path) => Calls.Add((nameof(AddSubtitleFile), path));
    public void SetLoop(TimeSpan? start, TimeSpan? end) => Calls.Add((nameof(SetLoop), (start, end)));
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    public void Push(PlaybackState state)
    {
        current = state;
        observer?.OnNext(state);
    }
    public IDisposable Subscribe(IObserver<PlaybackState> listener)
    {
        observer = listener;
        listener.OnNext(current);
        return new Subscription(() => observer = null);
    }
    private sealed class Subscription(Action unsubscribe) : IDisposable
    {
        public void Dispose() => unsubscribe();
    }
}
