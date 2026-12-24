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
    private readonly HashSet<string> unavailableIds = new(StringComparer.Ordinal);

    private bool started;
    private bool paused;
    private bool isRunning;
    private bool rerunRequested;
    private bool disposed;
    private int suppressSelfNotify;
    private CancellationTokenSource? runCts;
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
        CancellationTokenSource? ctsToRun = null;
        lock (gate)
        {
            if (disposed || paused)
                return;
            if (isRunning)
            {
                rerunRequested = true;
                return;
            }
            isRunning = true;
            rerunRequested = false;
            runCts = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            ctsToRun = runCts;
            idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        _ = Task.Run(() => RunLoopAsync(ctsToRun));
    }

    public void SetPaused(bool paused)
    {
        CancellationTokenSource? ctsToCancel = null;
        var logEvent = false;
        lock (gate)
        {
            if (disposed || this.paused == paused)
                return;
            this.paused = paused;
            logEvent = true;
            if (paused)
                ctsToCancel = runCts;
        }

        if (logEvent)
            log.Write("probe", paused ? "paused" : "resumed");

        if (paused)
        {
            try
            {
                ctsToCancel?.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
        }
        else
        {
            Trigger();
        }
    }

    public void RetryUnavailable()
    {
        lock (gate)
        {
            if (disposed)
                return;
            unavailableIds.Clear();
        }
        Trigger();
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

    private async Task RunLoopAsync(CancellationTokenSource currentRunCts)
    {
        var exiting = false;
        try
        {
            while (true)
            {
                var token = currentRunCts.Token;
                if (token.IsCancellationRequested)
                {
                    if (!TryRestartForResume(ref currentRunCts))
                    {
                        exiting = true;
                        break;
                    }
                    continue;
                }

                int skipCount;
                HashSet<string> skippedSnapshot;
                lock (gate)
                {
                    if (paused || disposed)
                    {
                        exiting = true;
                        break;
                    }
                    skippedSnapshot = new HashSet<string>(unavailableIds, StringComparer.Ordinal);
                    skipCount = skippedSnapshot.Count;
                }

                var candidates = repository.ListProbePending(prober.Version, BatchLimit + skipCount);
                var targets = new List<ProbeTarget>(Math.Min(candidates.Count, BatchLimit));
                foreach (var item in candidates)
                {
                    if (skippedSnapshot.Contains(item.MediaId))
                        continue;
                    targets.Add(item);
                    if (targets.Count >= BatchLimit)
                        break;
                }

                if (targets.Count == 0)
                {
                    lock (gate)
                    {
                        if (paused || disposed || !rerunRequested)
                        {
                            exiting = true;
                            break;
                        }
                        rerunRequested = false;
                    }
                    continue;
                }

                var processedSinceNotify = 0;
                foreach (var target in targets)
                {
                    if (token.IsCancellationRequested)
                        break;

                    var frameName = $"{target.MediaId}.jpg";
                    var framePath = Path.Combine(paths.FramesDirectory, frameName);
                    var watch = Stopwatch.StartNew();
                    MediaProbeResult? result = null;
                    var unavailable = false;
                    try
                    {
                        result = await prober.ProbeAsync(target.Path, framePath, token);
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (MediaUnavailableException)
                    {
                        unavailable = true;
                    }
                    catch (Exception)
                    {
                        result = null;
                    }
                    watch.Stop();

                    if (unavailable)
                    {
                        lock (gate)
                            unavailableIds.Add(target.MediaId);
                        log.Write("probe", FormattableString.Invariant($"{target.MediaId} unavailable {watch.ElapsedMilliseconds}"));
                        continue;
                    }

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

                if (token.IsCancellationRequested)
                {
                    if (!TryRestartForResume(ref currentRunCts))
                    {
                        exiting = true;
                        break;
                    }
                }
            }
        }
        finally
        {
            TaskCompletionSource? toComplete = null;
            CancellationTokenSource? restartCts = null;
            lock (gate)
            {
                if (exiting && !disposed && !lifetime.IsCancellationRequested && !paused && rerunRequested)
                {
                    rerunRequested = false;
                    restartCts = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
                    runCts = restartCts;
                }
                else
                {
                    if (ReferenceEquals(runCts, currentRunCts))
                        runCts = null;
                    isRunning = false;
                    rerunRequested = false;
                    toComplete = idle;
                }
            }
            currentRunCts.Dispose();
            if (restartCts is not null)
                _ = Task.Run(() => RunLoopAsync(restartCts));
            else
                toComplete?.TrySetResult();
        }
    }

    private bool TryRestartForResume(ref CancellationTokenSource currentRunCts)
    {
        CancellationTokenSource? next = null;
        var old = currentRunCts;
        lock (gate)
        {
            if (disposed || lifetime.IsCancellationRequested || paused || !rerunRequested)
                return false;
            rerunRequested = false;
            next = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            runCts = next;
        }
        old.Dispose();
        currentRunCts = next;
        return true;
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
        CancellationTokenSource? ctsToCancel;
        lock (gate)
        {
            if (disposed)
                return;
            disposed = true;
            ctsToCancel = runCts;
        }
        changes.Changed -= OnLibraryChanged;
        try
        {
            ctsToCancel?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
        lifetime.Cancel();
        lifetime.Dispose();
    }
}
