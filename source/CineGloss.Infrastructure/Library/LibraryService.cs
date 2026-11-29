using System.Diagnostics;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;

namespace CineGloss.Infrastructure.Library;

public sealed class LibraryService(
    ILibraryRepository repository,
    LibraryScanner scanner,
    LibraryChanges changes,
    IDelay delay,
    IAppLog log,
    Func<string, ILibraryWatcher> createWatcher) : ILibraryService, IDisposable
{
    private static readonly TimeSpan DebounceInterval = TimeSpan.FromSeconds(2);

    private readonly object gate = new();
    private readonly Queue<long> queue = new();
    private readonly HashSet<long> queued = [];
    private readonly Dictionary<long, ILibraryWatcher> watchers = [];
    private readonly Dictionary<long, CancellationTokenSource> debounces = [];
    private readonly CancellationTokenSource lifetime = new();

    private bool isProcessing;
    private bool isScanning;
    private bool disposed;
    private TaskCompletionSource idle = CreateCompletedIdle();

    public IReadOnlyList<LibraryRoot> Roots => repository.ListRoots();

    public bool IsScanning
    {
        get { lock (gate) return isScanning; }
    }

    public void Start()
    {
        var roots = repository.ListRoots();
        foreach (var root in roots)
        {
            EnsureWatcher(root);
            Enqueue(root.Id);
        }
    }

    public LibraryRoot AddFolder(string path)
    {
        var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var root = repository.AddRoot(fullPath, DateTimeOffset.UtcNow);
        EnsureWatcher(root);
        changes.Notify();
        Enqueue(root.Id);
        return root;
    }

    public void RemoveFolder(long rootId)
    {
        DisposeWatcherAndDebounce(rootId);
        repository.RemoveRoot(rootId);
        changes.Notify();
    }

    public void RescanAll()
    {
        foreach (var root in repository.ListRoots())
            Enqueue(root.Id);
    }

    public Task WhenIdleAsync()
    {
        lock (gate)
            return idle.Task;
    }

    private void EnsureWatcher(LibraryRoot root)
    {
        lock (gate)
        {
            if (disposed || watchers.ContainsKey(root.Id))
                return;

            var watcher = createWatcher(root.Path);
            watcher.Changed += (_, _) => ScheduleDebouncedScan(root.Id);
            watcher.Overflowed += (_, _) =>
            {
                CancelDebounce(root.Id);
                Enqueue(root.Id);
            };
            watchers[root.Id] = watcher;
        }
    }

    private void ScheduleDebouncedScan(long rootId)
    {
        CancellationTokenSource cts;
        lock (gate)
        {
            if (disposed || !watchers.ContainsKey(rootId))
                return;

            if (debounces.TryGetValue(rootId, out var previous))
            {
                previous.Cancel();
                previous.Dispose();
            }

            cts = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            debounces[rootId] = cts;
        }

        _ = RunDebounceAsync(rootId, cts);
    }

    private async Task RunDebounceAsync(long rootId, CancellationTokenSource cts)
    {
        try
        {
            await delay.DelayAsync(DebounceInterval, cts.Token);
            Enqueue(rootId);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            lock (gate)
            {
                if (debounces.TryGetValue(rootId, out var current) && ReferenceEquals(current, cts))
                    debounces.Remove(rootId);
            }
            cts.Dispose();
        }
    }

    private void CancelDebounce(long rootId)
    {
        CancellationTokenSource? previous;
        lock (gate)
        {
            if (!debounces.Remove(rootId, out previous))
                return;
        }
        previous.Cancel();
        previous.Dispose();
    }

    private void DisposeWatcherAndDebounce(long rootId)
    {
        ILibraryWatcher? watcher;
        CancellationTokenSource? debounce;
        lock (gate)
        {
            watchers.Remove(rootId, out watcher);
            debounces.Remove(rootId, out debounce);
        }
        debounce?.Cancel();
        debounce?.Dispose();
        watcher?.Dispose();
    }

    private void Enqueue(long rootId)
    {
        var startLoop = false;
        lock (gate)
        {
            if (disposed)
                return;

            if (queued.Add(rootId))
                queue.Enqueue(rootId);

            if (!isProcessing)
            {
                isProcessing = true;
                idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                startLoop = true;
            }
        }

        if (startLoop)
            _ = ProcessQueueAsync();
    }

    private async Task ProcessQueueAsync()
    {
        SetScanning(true);
        try
        {
            while (true)
            {
                long rootId;
                lock (gate)
                {
                    if (disposed || queue.Count == 0)
                        break;
                    rootId = queue.Dequeue();
                    queued.Remove(rootId);
                }

                var root = repository.ListRoots().FirstOrDefault(r => r.Id == rootId);
                if (root is null)
                    continue;

                var watch = Stopwatch.StartNew();
                var result = await scanner.ScanAsync(root, lifetime.Token);
                watch.Stop();

                var a = result.Applied;
                log.Write("library", FormattableString.Invariant($"scan {rootId} {a.Added}/{a.Updated}/{a.Relinked}/{a.Missing} {watch.ElapsedMilliseconds}"));
                if (!result.WasOffline && (a.Added > 0 || a.Updated > 0 || a.Relinked > 0 || a.Missing > 0))
                    changes.Notify();
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            TaskCompletionSource toComplete;
            lock (gate)
            {
                isProcessing = false;
                isScanning = false;
                toComplete = idle;
            }
            changes.Notify();
            toComplete.TrySetResult();
        }
    }

    private void SetScanning(bool value)
    {
        var changed = false;
        lock (gate)
        {
            if (isScanning != value)
            {
                isScanning = value;
                changed = true;
            }
        }
        if (changed)
            changes.Notify();
    }

    private static TaskCompletionSource CreateCompletedIdle()
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        tcs.SetResult();
        return tcs;
    }

    public void Dispose()
    {
        List<ILibraryWatcher> toDisposeWatchers;
        List<CancellationTokenSource> toDisposeDebounces;
        lock (gate)
        {
            if (disposed)
                return;
            disposed = true;
            toDisposeWatchers = [.. watchers.Values];
            watchers.Clear();
            toDisposeDebounces = [.. debounces.Values];
            debounces.Clear();
            queue.Clear();
            queued.Clear();
        }

        lifetime.Cancel();
        foreach (var debounce in toDisposeDebounces)
        {
            debounce.Cancel();
            debounce.Dispose();
        }
        foreach (var watcher in toDisposeWatchers)
            watcher.Dispose();
        lifetime.Dispose();
    }
}
