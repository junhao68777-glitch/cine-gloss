using CineGloss.Core.Abstractions;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Player;

public sealed class WatchProgressTrackerTests
{
    private readonly ManualTimerFactory timers = new();
    private readonly MemoryHistory history = new();
    private readonly MemorySettings settings = new();
    private const string Id = "media";
    private static readonly PlaybackState Ready = PlaybackState.Initial with
    {
        IsLoaded = true, Position = TimeSpan.FromSeconds(30), Duration = TimeSpan.FromMinutes(1)
    };

    [Fact]
    public void Saves_every_five_seconds_while_playing()
    {
        var tracker = Create();
        tracker.Update(Ready);
        timers.Advance(TimeSpan.FromMilliseconds(4900));
        Assert.Equal(0, history.SaveCount);
        timers.Advance(TimeSpan.FromMilliseconds(100));
        Assert.Equal(1, history.SaveCount);
        timers.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(2, history.SaveCount);
        tracker.Stop();
    }

    [Fact]
    public void Pausing_saves_once_and_stops_timer()
    {
        var tracker = Create();
        tracker.Update(Ready);
        tracker.Update(Ready with { IsPaused = true });
        tracker.Update(Ready with { IsPaused = true });
        timers.Advance(TimeSpan.FromSeconds(20));
        Assert.Equal(1, history.SaveCount);
        tracker.Stop();
    }

    [Fact]
    public void Stop_persists_the_position_and_disposes_the_timer()
    {
        var tracker = Create();
        tracker.Update(Ready);
        tracker.Stop();
        tracker.Stop();
        timers.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(1, history.SaveCount);
        Assert.Equal(Ready.Position, history.Find(Id)?.Position);
    }

    [Theory]
    [InlineData(57, false)]
    [InlineData(30, true)]
    public void Completed_reads_current_threshold_or_end_of_file(int seconds, bool ended)
    {
        var tracker = Create();
        tracker.Update(Ready with { Position = TimeSpan.FromSeconds(seconds), IsEnded = ended });
        settings.Update(s => s with { Playback = s.Playback with { WatchedThresholdPercent = 10 } });
        tracker.Stop();
        Assert.True(history.Find(Id)?.IsCompleted);
    }

    [Fact]
    public void Nothing_saved_before_loaded()
    {
        var tracker = Create();
        tracker.Update(PlaybackState.Initial);
        timers.Advance(TimeSpan.FromSeconds(10));
        tracker.Stop();
        Assert.Equal(0, history.SaveCount);
    }

    private WatchProgressTracker Create() => new(Id, history, settings, new FixedClock(), timers);

    [Fact]
    public void Reports_start_pause_and_stop()
    {
        var reporter = new Reporter();
        var tracker = new WatchProgressTracker(Id, history, settings, new FixedClock(), timers, reporter);
        var playing = Ready with { HasStarted = true };
        tracker.Update(playing);
        tracker.Update(playing with { IsPaused = true });
        tracker.Stop();
        Assert.Equal(["started", "paused", "stopped"], reporter.Events);
    }

    [Fact]
    public void Reports_progress_every_thirty_seconds()
    {
        var clock = new Clock();
        var reporter = new Reporter();
        var tracker = new WatchProgressTracker(Id, history, settings, clock, timers, reporter);
        tracker.Update(Ready with { HasStarted = true });
        for (var i = 0; i < 7; i++)
        {
            clock.UtcNow += TimeSpan.FromSeconds(5);
            timers.Advance(TimeSpan.FromSeconds(5));
        }
        Assert.Equal(["started", "progress"], reporter.Events);
        tracker.Stop();
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UnixEpoch;
    }

    private sealed class Reporter : IPlaybackReporter
    {
        public List<string> Events { get; } = [];
        public event EventHandler<ServerNotice>? Notice { add { } remove { } }
        public void Started(string mediaId, TimeSpan position) => Events.Add("started");
        public void Progress(string mediaId, TimeSpan position, bool paused) => Events.Add(paused ? "paused" : "progress");
        public void Stopped(string mediaId, TimeSpan position, bool completed) => Events.Add("stopped");
    }
}
