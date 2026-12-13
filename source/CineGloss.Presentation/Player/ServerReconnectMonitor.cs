using CineGloss.Core.Abstractions;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;
using CineGloss.Presentation.Threading;
using ITimer = CineGloss.Presentation.Threading.ITimer;

namespace CineGloss.Presentation.Player;

public enum ReconnectPhase { Connected, Reconnecting, ConnectionLost }

public sealed class ServerReconnectMonitor : IDisposable
{
    private readonly Func<CancellationToken, Task> ping;
    private readonly IClock clock;
    private readonly ITimer timer;
    private DateTimeOffset? bufferingSince;
    private DateTimeOffset deadline;
    private DateTimeOffset nextPing;
    private CancellationTokenSource? attempt;
    private bool buffering;
    private bool streamFailed;
    private bool checking;
    private bool reopening;
    private bool reachable;
    private bool disposed;

    public ServerReconnectMonitor(Func<CancellationToken, Task> ping, ITimerFactory timers, IClock clock)
    {
        this.ping = ping;
        this.clock = clock;
        timer = timers.Create(TimeSpan.FromSeconds(1), repeating: true);
        timer.Tick += OnTick;
    }

    public ReconnectPhase Phase { get; private set; }
    public CancellationToken AttemptToken => attempt?.Token ?? new CancellationToken(true);
    public event EventHandler? PhaseChanged;
    public event EventHandler? ReopenRequested;

    public void Update(PlaybackState state)
    {
        if (disposed)
            return;
        buffering = state.IsBuffering;
        streamFailed |= state.StreamFailed;
        if (Phase == ReconnectPhase.Connected)
        {
            if (streamFailed)
                Begin();
            else if (buffering)
            {
                bufferingSince ??= clock.UtcNow;
                if (!timer.IsRunning) timer.Start();
            }
            else
            {
                bufferingSince = null;
                timer.Stop();
            }
        }
        else if (Phase == ReconnectPhase.Reconnecting && reachable && !buffering && !streamFailed)
        {
            Finish(ReconnectPhase.Connected);
        }
    }

    public void Retry()
    {
        if (!disposed && Phase == ReconnectPhase.ConnectionLost)
            Begin();
    }

    public void ReopenCompleted(CancellationToken token, bool succeeded)
    {
        if (attempt is null || attempt.Token != token || !reopening)
            return;
        reopening = false;
        if (succeeded)
        {
            streamFailed = false;
            Finish(ReconnectPhase.Connected);
        }
    }

    private void Begin()
    {
        var now = clock.UtcNow;
        deadline = now.AddSeconds(15);
        nextPing = now.AddSeconds(3);
        attempt = new CancellationTokenSource();
        reachable = false;
        bufferingSince = null;
        if (!timer.IsRunning) timer.Start();
        SetPhase(ReconnectPhase.Reconnecting);
    }

    private async void OnTick(object? sender, EventArgs args)
    {
        var now = clock.UtcNow;
        if (Phase == ReconnectPhase.Connected && bufferingSince is { } since && now - since >= TimeSpan.FromSeconds(5))
            Begin();
        if (attempt is not { } current)
            return;
        if (now >= deadline)
        {
            Finish(ReconnectPhase.ConnectionLost);
            return;
        }
        if (now < nextPing || checking || reopening)
            return;
        nextPing = now.AddSeconds(3);
        checking = true;
        try
        {
            await ping(current.Token);
            if (attempt != current)
                return;
            reachable = true;
            if (streamFailed)
            {
                reopening = true;
                ReopenRequested?.Invoke(this, EventArgs.Empty);
            }
            else if (!buffering)
                Finish(ReconnectPhase.Connected);
        }
        catch (Exception error) when (error is MediaServerException or HttpRequestException or TimeoutException)
        {
            if (attempt == current)
                reachable = false;
        }
        catch (OperationCanceledException) when (attempt != current) { }
        finally
        {
            if (attempt == current)
                checking = false;
        }
    }

    private void Finish(ReconnectPhase phase)
    {
        ClearAttempt();
        timer.Stop();
        SetPhase(phase);
    }

    private void ClearAttempt()
    {
        var previous = attempt;
        attempt = null;
        checking = false;
        reopening = false;
        previous?.Cancel();
        previous?.Dispose();
    }

    private void SetPhase(ReconnectPhase phase)
    {
        Phase = phase;
        PhaseChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        disposed = true;
        ClearAttempt();
        timer.Tick -= OnTick;
        timer.Dispose();
    }
}
