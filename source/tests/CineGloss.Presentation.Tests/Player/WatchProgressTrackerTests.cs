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
}
