using CineGloss.Core.Abstractions;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Player;

public sealed class ServerReconnectMonitorTests
{
    private readonly ManualTimerFactory timers = new();
    private readonly Clock clock = new();
    private static PlaybackState Buffering => PlaybackState.Initial with { IsBuffering = true };
    private static PlaybackState Failed => PlaybackState.Initial with { StreamFailed = true };

    [Fact]
    public void Buffering_for_five_seconds_starts_reconnecting()
    {
        using var monitor = Create();
        monitor.Update(Buffering);
        Advance(4);
        Assert.Equal(ReconnectPhase.Connected, monitor.Phase);
        Advance(1);
        Assert.Equal(ReconnectPhase.Reconnecting, monitor.Phase);
    }

    [Fact]
    public void Short_buffering_is_ignored()
    {
        using var monitor = Create();
        monitor.Update(Buffering);
        Advance(4);
        monitor.Update(PlaybackState.Initial);
        Advance(16);
        Assert.Equal(ReconnectPhase.Connected, monitor.Phase);
    }

    [Fact]
    public void Ping_success_after_stream_failure_requests_reopen()
    {
        using var monitor = new ServerReconnectMonitor(_ => Task.CompletedTask, timers, clock);
        var requests = 0;
        monitor.ReopenRequested += (_, _) => requests++;
        monitor.Update(Failed);
        Advance(3);
        Assert.Equal(1, requests);
        Assert.Equal(ReconnectPhase.Reconnecting, monitor.Phase);
        monitor.ReopenCompleted(monitor.AttemptToken, true);
        Assert.Equal(ReconnectPhase.Connected, monitor.Phase);
    }

    [Fact]
    public void Fifteen_seconds_without_success_loses_connection()
    {
        var pings = 0;
        using var monitor = new ServerReconnectMonitor(_ =>
        {
            pings++;
            return Task.FromException(new MediaServerException(MediaServerError.Unreachable));
        }, timers, clock);
        monitor.Update(Failed);
        Advance(14);
        Assert.Equal(ReconnectPhase.Reconnecting, monitor.Phase);
        Assert.Equal(4, pings);
        Advance(1);
        Assert.Equal(ReconnectPhase.ConnectionLost, monitor.Phase);
    }

    [Fact]
    public void Retry_restarts_window()
    {
        using var monitor = Create();
        monitor.Update(Failed);
        var original = monitor.AttemptToken;
        Advance(15);
        Assert.True(original.IsCancellationRequested);
        monitor.Retry();
        Advance(14);
        Assert.Equal(ReconnectPhase.Reconnecting, monitor.Phase);
        Advance(1);
        Assert.Equal(ReconnectPhase.ConnectionLost, monitor.Phase);
    }

    private ServerReconnectMonitor Create() =>
        new(_ => Task.FromException(new MediaServerException(MediaServerError.Unreachable)), timers, clock);

    private void Advance(int seconds)
    {
        for (var i = 0; i < seconds; i++)
        {
            clock.UtcNow = clock.UtcNow.AddSeconds(1);
            timers.Advance(TimeSpan.FromSeconds(1));
        }
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UnixEpoch;
    }
}
