using CineGloss.Core.Playback;

namespace CineGloss.Infrastructure.Tests.Mpv;

internal static class EngineTestExtensions
{
    public static async Task<PlaybackState> WaitForAsync(
        this IPlaybackEngine engine, Func<PlaybackState, bool> predicate, TimeSpan timeout)
    {
        var result = new TaskCompletionSource<PlaybackState>(TaskCreationOptions.RunContinuationsAsynchronously);
        PlaybackState? last = null;
        using var subscription = engine.State.Subscribe(new PlaybackObserver(state =>
        {
            Volatile.Write(ref last, state);
            if (predicate(state))
                result.TrySetResult(state);
        }));

        try
        {
            return await result.Task.WaitAsync(timeout, TestContext.Current.CancellationToken);
        }
        catch (TimeoutException exception)
        {
            throw new TimeoutException($"Playback state did not match within {timeout}. Last state: {Volatile.Read(ref last)}", exception);
        }
    }

    internal sealed class PlaybackObserver(Action<PlaybackState> onNext) : IObserver<PlaybackState>
    {
        public void OnNext(PlaybackState value) => onNext(value);
        public void OnCompleted() { }
        public void OnError(Exception error) { }
    }
}
