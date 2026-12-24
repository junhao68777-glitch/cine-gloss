using Android.Content;
using Android.OS;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation.Queue;

namespace CineGloss.App.Android.Translation;

internal sealed class TranslationServiceController : IDisposable
{
    private const string WakeLockTag = "CineGloss:Translation";
    private readonly Context context;
    private readonly TranslationQueue queue;
    private readonly IAppLog log;
    private readonly object gate = new();
    private PowerManager.WakeLock? wakeLock;
    private bool serviceRunning;
    private bool disposed;

    public TranslationServiceController(Context context, TranslationQueue queue, IAppLog log)
    {
        this.context = context;
        this.queue = queue;
        this.log = log;
        queue.Changed += OnQueueChanged;
        Sync();
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
                return;
            disposed = true;
        }
        queue.Changed -= OnQueueChanged;
        ReleaseWakeLock();
    }

    private void OnQueueChanged(object? sender, TranslationChanged e) => Sync();

    private void Sync()
    {
        bool hasActive;
        bool holdWakeLock;
        string? title;
        bool start;
        bool stop;
        lock (gate)
        {
            if (disposed)
                return;
            var active = queue.ActiveJobs;
            hasActive = active.Count > 0;
            holdWakeLock = active.Any(job => job.Wait == TranslationWait.None);
            title = active.FirstOrDefault()?.Title;
            start = hasActive && !serviceRunning;
            stop = !hasActive && serviceRunning;
            if (start)
                serviceRunning = true;
            else if (stop)
                serviceRunning = false;
        }

        if (holdWakeLock)
            AcquireWakeLock();
        else
            ReleaseWakeLock();

        if (start)
            StartService(title);
        else if (stop)
            StopService();
    }

    private void StartService(string? title)
    {
        try
        {
            using var intent = new Intent(context, typeof(TranslationForegroundService));
            if (!string.IsNullOrWhiteSpace(title))
                intent.PutExtra(TranslationForegroundService.ExtraTitle, title);
            context.StartForegroundService(intent);
            log.Write("translation.service", "state=started");
        }
        catch (Exception ex)
        {
            lock (gate)
                serviceRunning = false;
            log.Write("translation.service", $"start_rejected={ex.GetType().Name}");
        }
    }

    private void StopService()
    {
        try
        {
            using var intent = new Intent(context, typeof(TranslationForegroundService));
            context.StopService(intent);
            log.Write("translation.service", "state=stopped");
        }
        catch (Exception ex)
        {
            log.Write("translation.service", $"stop_failed={ex.GetType().Name}");
        }
    }

    private void AcquireWakeLock()
    {
        lock (gate)
        {
            if (disposed)
                return;
            if (wakeLock is null)
            {
                if (context.GetSystemService(Context.PowerService) is not PowerManager power)
                    return;
                wakeLock = power.NewWakeLock(WakeLockFlags.Partial, WakeLockTag);
                wakeLock?.SetReferenceCounted(false);
            }
            if (wakeLock is { IsHeld: false })
            {
                wakeLock.Acquire();
                log.Write("translation.wakelock", "state=held");
            }
        }
    }

    private void ReleaseWakeLock()
    {
        lock (gate)
        {
            if (wakeLock is { IsHeld: true })
            {
                try { wakeLock.Release(); } catch { }
                log.Write("translation.wakelock", "state=released");
            }
        }
    }
}
