using System.Diagnostics;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Infrastructure.Storage;

namespace CineGloss.Infrastructure.Library;

public sealed class MediaProbeWorker(
    ILibraryRepository repository,
    IMediaProber prober,
    LibraryChanges changes,
    AppDataPaths paths,
    IAppLog log) : IDisposable
{
    private const int BatchLimit = 20;
    private const int NotifyEvery = 5;

    private readonly object gate = new();
    private readonly CancellationTokenSource lifetime = new();

    private bool started;
    private bool isRunning;
    private bool rerunRequested;
    private bool disposed;
    private int suppressSelfNotify;
    private TaskCompletionSource idle = CreateCompletedIdle();

    public void Start()
    {
        lock (gate)
        {
            if (disposed || started)
                return;
            started = true;
        }
        changes.Changed += OnLibraryChanged;
        Trigger();
    }

    public void Trigger()
    {
        var launch = false;
        lock (gate)
        {
            if (disposed)
                return;
            if (isRunning)
            {
                rerunRequested = true;
                return;
            }
            isRunning = true;
            rerunRequested = false;
            idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            launch = true;
        }

        if (launch)
            _ = RunLoopAsync();
    }

    public Task WhenIdleAsync()
    {
        lock (gate)
            return idle.Task;
    }

    private void OnLibraryChanged(object? sender, EventArgs e)
    {
        if (Volatile.Read(ref suppressSelfNotify) > 0)
            return;
        Trigger();
    }

    private async Task RunLoopAsync()
    {
        try
        {
            while (!lifetime.IsCancellationRequested)
            {
                var targets = repository.ListProbePending(prober.Version, BatchLimit);
                if (targets.Count == 0)
                {
                    lock (gate)
                    {
                        if (!rerunRequested)
                            break;
                        rerunRequested = false;
                    }
                    continue;
                }

                var processedSinceNotify = 0;
                foreach (var target in targets)
                {
                    if (lifetime.IsCancellationRequested)
                        break;

                    var frameName = $"{target.MediaId}.jpg";
                    var framePath = Path.Combine(paths.FramesDirectory, frameName);
                    var watch = Stopwatch.StartNew();
                    MediaProbeResult? result = null;
                    try
                    {
                        result = await prober.ProbeAsync(target.Path, framePath, lifetime.Token);
                    }
                    catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception)
                    {
                        result = null;
                    }
                    watch.Stop();

                    var ok = result is not null;
                    repository.SaveProbe(
                        target.MediaId,
                        result?.Tech,
                        result is { FrameWritten: true } ? frameName : null,
                        prober.Version);
                    log.Write("probe", FormattableString.Invariant($"{target.MediaId} {(ok ? "ok" : "failed")} {watch.ElapsedMilliseconds}"));

                    processedSinceNotify++;
                    if (processedSinceNotify >= NotifyEvery)
                    {
                        NotifySafely();
                        processedSinceNotify = 0;
                    }
                }

                if (processedSinceNotify > 0)
                    NotifySafely();
            }
        }
        finally
        {
            TaskCompletionSource toComplete;
            lock (gate)
            {
                isRunning = false;
                rerunRequested = false;
                toComplete = idle;
            }
            toComplete.TrySetResult();
        }
    }

    private void NotifySafely()
    {
        Interlocked.Increment(ref suppressSelfNotify);
        try
        {
            changes.Notify();
        }
        finally
        {
            Interlocked.Decrement(ref suppressSelfNotify);
        }
    }

    private static TaskCompletionSource CreateCompletedIdle()
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        tcs.SetResult();
        return tcs;
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
                return;
            disposed = true;
        }
        changes.Changed -= OnLibraryChanged;
        lifetime.Cancel();
        lifetime.Dispose();
    }
}
