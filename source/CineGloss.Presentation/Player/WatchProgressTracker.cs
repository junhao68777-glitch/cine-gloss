using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Core.MediaServers;
using CineGloss.Presentation.Threading;

namespace CineGloss.Presentation.Player;

public sealed class WatchProgressTracker
{
    private readonly string mediaId;
    private readonly IWatchHistoryRepository history;
    private readonly ISettingsStore settings;
    private readonly IClock clock;
    private readonly IPlaybackReporter? reporter;
    private readonly Threading.ITimer timer;
    private PlaybackState state = PlaybackState.Initial;
    private DateTimeOffset lastReport;
    private bool reporting;
    private bool playbackStopped;
    private bool stopped;

    public WatchProgressTracker(string mediaId, IWatchHistoryRepository history, ISettingsStore settings, IClock clock, ITimerFactory timers,
        IPlaybackReporter? reporter = null)
    {
        this.mediaId = mediaId;
        this.history = history;
        this.settings = settings;
        this.clock = clock;
        this.reporter = reporter;
        timer = timers.Create(TimeSpan.FromSeconds(5), repeating: true);
        timer.Tick += OnTick;
    }

    public void Update(PlaybackState next)
    {
        if (stopped)
            return;
        var paused = !state.IsPaused && next.IsPaused;
        var ended = !state.IsEnded && next.IsEnded;
        var resumed = (state.IsPaused || state.IsEnded) && !next.IsPaused && !next.IsEnded;
        if (reporter is not null && next.IsLoaded && next.HasStarted && (!reporting || (playbackStopped && resumed)))
        {
            reporter.Started(mediaId, next.Position);
            reporting = true;
            playbackStopped = false;
            lastReport = clock.UtcNow;
        }
        if (!next.IsLoaded && state.IsLoaded && reporting)
            return;
        state = next;
        if (state.IsLoaded && !state.IsPaused && !state.IsEnded)
        {
            if (!timer.IsRunning)
                timer.Start();
        }
        else if (timer.IsRunning)
            timer.Stop();
        if (paused || ended)
        {
            if (Save() is { } record && reporting && !playbackStopped)
            {
                if (ended)
                    ReportStopped(record);
                else
                    ReportProgress(record, paused: true);
            }
        }
    }

    public void Stop()
    {
        if (stopped)
            return;
        stopped = true;
        timer.Tick -= OnTick;
        timer.Dispose();
        if (Save() is { } record && reporting && !playbackStopped)
            ReportStopped(record);
    }

    private void OnTick(object? sender, EventArgs args)
    {
        if (Save() is { } record && reporting && !playbackStopped
            && record.LastWatchedUtc - lastReport >= TimeSpan.FromSeconds(30))
            ReportProgress(record, paused: false);
    }

    private void ReportProgress(WatchRecord record, bool paused)
    {
        reporter?.Progress(mediaId, record.Position, paused);
        lastReport = record.LastWatchedUtc;
    }

    private void ReportStopped(WatchRecord record)
    {
        reporter?.Stopped(mediaId, record.Position, record.IsCompleted);
        playbackStopped = true;
    }

    private WatchRecord? Save()
    {
        if (!state.IsLoaded)
            return null;
        var completed = state.IsEnded || ResumePolicy.IsCompleted(state.Position, state.Duration, settings.Current.Playback.WatchedThresholdPercent);
        var record = new WatchRecord(mediaId, clock.UtcNow, state.Position, state.Duration, completed);
        history.Save(record);
        return record;
    }
}
