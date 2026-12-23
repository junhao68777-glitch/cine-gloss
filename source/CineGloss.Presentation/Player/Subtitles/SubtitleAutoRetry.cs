using System.ComponentModel;
using CineGloss.Presentation.Threading;
using ITimer = CineGloss.Presentation.Threading.ITimer;

namespace CineGloss.Presentation.Player.Subtitles;

public sealed class SubtitleAutoRetry : IDisposable
{
    private const int MaxRetries = 3;
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    private readonly PlayerSubtitles subtitles;
    private readonly Func<CancellationToken, Task> ping;
    private readonly ITimer timer;
    private CancellationTokenSource? pingCts;
    private int retries;
    private bool pingInFlight;
    private bool disposed;

    public SubtitleAutoRetry(PlayerSubtitles subtitles, Func<CancellationToken, Task> ping, ITimerFactory timers)
    {
        this.subtitles = subtitles;
        this.ping = ping;
        timer = timers.Create(Interval, repeating: true);
        timer.Tick += OnTick;
        subtitles.PropertyChanged += OnSubtitlesChanged;
        UpdateTimer();
    }

    public void RetryNow()
    {
        if (disposed)
            return;
        retries = 0;
        CancelPing();
        timer.Stop();
        subtitles.Retry();
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        subtitles.PropertyChanged -= OnSubtitlesChanged;
        timer.Tick -= OnTick;
        timer.Dispose();
        CancelPing();
    }

    private void OnSubtitlesChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (disposed || e.PropertyName is not (nameof(PlayerSubtitles.Status) or nameof(PlayerSubtitles.FailureReason)))
            return;
        if (subtitles.Status == SubtitleLoadStatus.Ready)
        {
            retries = 0;
            CancelPing();
        }
        UpdateTimer();
    }

    private void UpdateTimer()
    {
        if (!disposed &&
            subtitles.Status == SubtitleLoadStatus.Failed &&
            subtitles.FailureReason == SubtitleFailureReason.Read &&
            retries < MaxRetries)
            timer.Start();
        else
            timer.Stop();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (disposed || pingInFlight)
            return;
        if (subtitles.Status != SubtitleLoadStatus.Failed ||
            subtitles.FailureReason != SubtitleFailureReason.Read ||
            retries >= MaxRetries)
        {
            timer.Stop();
            return;
        }
        pingInFlight = true;
        var cts = new CancellationTokenSource();
        pingCts = cts;
        _ = PingAndRetryAsync(cts);
    }

    private async Task PingAndRetryAsync(CancellationTokenSource cts)
    {
        var ok = false;
        try
        {
            await ping(cts.Token);
            ok = !cts.IsCancellationRequested;
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested) { }
        catch { }
        finally
        {
            if (ReferenceEquals(pingCts, cts))
                pingCts = null;
            cts.Dispose();
            pingInFlight = false;
        }

        if (!ok || disposed)
            return;
        if (subtitles.Status != SubtitleLoadStatus.Failed ||
            subtitles.FailureReason != SubtitleFailureReason.Read ||
            retries >= MaxRetries)
        {
            timer.Stop();
            return;
        }
        retries++;
        timer.Stop();
        subtitles.Retry();
    }

    private void CancelPing()
    {
        if (pingCts is not { } cts)
            return;
        pingCts = null;
        cts.Cancel();
    }
}
