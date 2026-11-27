using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Presentation.Threading;

namespace CineGloss.Presentation.Player;

public sealed class WatchProgressTracker
{
    private readonly string mediaId;
    private readonly IWatchHistoryRepository history;
    private readonly ISettingsStore settings;
    private readonly IClock clock;
    private readonly Threading.ITimer timer;
    private PlaybackState state = PlaybackState.Initial;
    private bool stopped;

    public WatchProgressTracker(string mediaId, IWatchHistoryRepository history, ISettingsStore settings, IClock clock, ITimerFactory timers)
    {
        this.mediaId = mediaId;
        this.history = history;
        this.settings = settings;
        this.clock = clock;
        timer = timers.Create(TimeSpan.FromSeconds(5), repeating: true);
        timer.Tick += OnTick;
    }

    public void Update(PlaybackState next)
    {
        if (stopped)
            return;
        var paused = !state.IsPaused && next.IsPaused;
        var ended = !state.IsEnded && next.IsEnded;
        state = next;
        if (state.IsLoaded && !state.IsPaused && !state.IsEnded)
        {
            if (!timer.IsRunning)
                timer.Start();
        }
        else if (timer.IsRunning)
            timer.Stop();
        if (paused || ended)
            Save();
    }

    public void Stop()
    {
        if (stopped)
            return;
        stopped = true;
        timer.Tick -= OnTick;
        timer.Dispose();
        Save();
    }

    private void OnTick(object? sender, EventArgs args) => Save();

    private void Save()
    {
        if (!state.IsLoaded)
            return;
        var completed = state.IsEnded || ResumePolicy.IsCompleted(state.Position, state.Duration, settings.Current.Playback.WatchedThresholdPercent);
        history.Save(new(mediaId, clock.UtcNow, state.Position, state.Duration, completed));
    }
}
