using System.Diagnostics;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;

namespace CineGloss.Infrastructure.Library;

public sealed class LibraryService(
    ILibraryRepository repository,
    LibraryScanner scanner,
    LibraryChanges changes,
    IDelay delay,
    IAppLog log,
    Func<string, ILibraryWatcher> createWatcher,
    IServerSyncRunner? servers = null,
    IMediaServerRepository? serverRepository = null) : ILibraryService, IDisposable
{
    private static readonly TimeSpan DebounceInterval = TimeSpan.FromSeconds(2);

    private readonly object gate = new();
    private abstract record LibraryJob(long Id);
    private sealed record RootJob(long RootId) : LibraryJob(RootId);
    private sealed record ServerJob(long ServerRowId) : LibraryJob(ServerRowId);

    private readonly Queue<LibraryJob> queue = new();
    private readonly HashSet<LibraryJob> queued = [];
    private readonly Dictionary<long, ILibraryWatcher> watchers = [];
    private readonly Dictionary<long, CancellationTokenSource> debounces = [];
    private readonly CancellationTokenSource lifetime = new();

    private LibraryScanStatus scanStatus = LibraryScanStatus.Idle;
    private bool disposed;
    private TaskCompletionSource idle = CreateCompletedIdle();

    public IReadOnlyList<LibraryRoot> Roots => repository.ListRoots();

    public bool IsScanning => ScanStatus.IsScanning;

    public LibraryScanStatus ScanStatus
    {
        get { lock (gate) return scanStatus; }
    }

    public event EventHandler? ScanStatusChanged;

    public void Start()
    {
        var roots = repository.ListRoots();
        foreach (var root in roots)
            EnsureWatcher(root);
        Enqueue(roots, EligibleServers(null));
    }

    public LibraryRoot AddFolder(string path)
    {
        var fullPath = LocalFilePath.TryParse(path, out _, out _)
            ? path.TrimEnd('/')
            : Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var root = repository.AddRoot(fullPath, DateTimeOffset.UtcNow);
        EnsureWatcher(root);
        changes.Notify();
        Enqueue([root]);
        return root;
    }

    public void RemoveFolder(long rootId)
    {
        DisposeWatcherAndDebounce(rootId);
        repository.RemoveRoot(rootId);
        changes.Notify();
    }

    public void RescanAll() => Enqueue(repository.ListRoots(), EligibleServers(null));

    public void SyncServers(IReadOnlyCollection<long>? serverRowIds = null) => Enqueue([], EligibleServers(serverRowIds));

    private IReadOnlyList<MediaServerInfo> EligibleServers(IReadOnlyCollection<long>? ids) => servers is null || serverRepository is null
        ? [] : serverRepository.List().Where(server => ids is null ? server.State != ServerState.Expired : ids.Contains(server.Id)).ToArray();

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
            watcher.Changed += (_, _) => ScheduleDebouncedScan(root);
            watcher.Overflowed += (_, _) =>
            {
                CancelDebounce(root.Id);
                Enqueue([root]);
            };
            watchers[root.Id] = watcher;
        }
    }

    private void ScheduleDebouncedScan(LibraryRoot root)
    {
        CancellationTokenSource cts;
        lock (gate)
        {
            if (disposed || !watchers.ContainsKey(root.Id))
                return;

            if (debounces.TryGetValue(root.Id, out var previous))
            {
                previous.Cancel();
                previous.Dispose();
            }

            cts = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            debounces[root.Id] = cts;
        }

        _ = RunDebounceAsync(root, cts);
    }

    private async Task RunDebounceAsync(LibraryRoot root, CancellationTokenSource cts)
    {
        try
        {
            await delay.DelayAsync(DebounceInterval, cts.Token);
            if (!cts.IsCancellationRequested)
                Enqueue([root]);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            lock (gate)
            {
                if (debounces.TryGetValue(root.Id, out var current) && ReferenceEquals(current, cts))
                    debounces.Remove(root.Id);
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

    private void Enqueue(IReadOnlyList<LibraryRoot> roots, IReadOnlyList<MediaServerInfo>? selectedServers = null)
    {
        var startLoop = false;
        var changed = false;
        CancellationToken ct = default;
        lock (gate)
        {
            if (disposed || (roots.Count == 0 && (selectedServers?.Count ?? 0) == 0))
                return;

            if (!scanStatus.IsScanning)
            {
                scanStatus = LibraryScanStatus.Idle with { IsScanning = true };
                idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                ct = lifetime.Token;
                startLoop = true;
            }

            var states = scanStatus.Roots.ToList();
            foreach (var root in roots)
            {
                var job = new RootJob(root.Id);
                if (!queued.Add(job))
                    continue;
                queue.Enqueue(job);
                var index = states.FindIndex(state => state.RootId == root.Id);
                var waiting = new RootScanState(root.Id, root.Path, RootScanPhase.Waiting, 0);
                if (index < 0)
                    states.Add(waiting);
                else if (states[index].Phase != RootScanPhase.Scanning)
                    states[index] = waiting;
                changed = true;
            }
            var remoteStates = scanStatus.Servers.ToList();
            foreach (var server in selectedServers ?? [])
            {
                var job = new ServerJob(server.Id);
                if (!queued.Add(job))
                    continue;
                queue.Enqueue(job);
                var index = remoteStates.FindIndex(state => state.ServerId == server.Id);
                var waiting = new ServerSyncState(server.Id, server.Name, server.Kind, SyncPhase.Waiting, 0);
                if (index < 0)
                    remoteStates.Add(waiting);
                else if (remoteStates[index].Phase != SyncPhase.Syncing)
                    remoteStates[index] = waiting;
                changed = true;
            }
            scanStatus = scanStatus with { Roots = states.AsReadOnly(), Servers = remoteStates.AsReadOnly() };
        }

        if (changed)
            ScanStatusChanged?.Invoke(this, EventArgs.Empty);
        if (startLoop)
            _ = Task.Run(() => ProcessQueueAsync(ct));
    }

    private async Task ProcessQueueAsync(CancellationToken ct)
    {
        TaskCompletionSource? completed = null;
        try
        {
            while (true)
            {
                LibraryJob job;
                lock (gate)
                {
                    if (disposed || queue.Count == 0)
                    {
                        completed = EndRound();
                        break;
                    }
                    job = queue.Dequeue();
                    queued.Remove(job);
                }

                if (job is ServerJob server)
                {
                    await SyncServerAsync(server, ct).ConfigureAwait(false);
                    continue;
                }
                var rootId = job.Id;
                var root = repository.ListRoots().FirstOrDefault(r => r.Id == rootId);
                if (root is null)
                {
                    lock (gate)
                        scanStatus = scanStatus with { Roots = scanStatus.Roots.Where(state => state.RootId != rootId).ToArray() };
                    ScanStatusChanged?.Invoke(this, EventArgs.Empty);
                    continue;
                }

                SetRootStatus(rootId, state => state with { Phase = RootScanPhase.Scanning, CheckedFiles = 0 });
                var watch = Stopwatch.StartNew();
                var progress = new ScanProgress(count => SetRootStatus(rootId, state => state with { CheckedFiles = count }));
                var result = await scanner.ScanAsync(root, progress, ct).ConfigureAwait(false);
                watch.Stop();

                var a = result.Applied;
                SetRootStatus(rootId, state => queued.Contains(job)
                    ? state with { Phase = RootScanPhase.Waiting, CheckedFiles = 0 }
                    : state with { Phase = result.WasOffline ? RootScanPhase.Offline : RootScanPhase.Done }, a);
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
            if (completed is null)
            {
                lock (gate)
                    completed = EndRound();
            }
            ScanStatusChanged?.Invoke(this, EventArgs.Empty);
            changes.Notify();
            completed.TrySetResult();
        }
    }

    // The queue and round switch to idle together while holding gate.
    private TaskCompletionSource EndRound()
    {
        scanStatus = scanStatus with { IsScanning = false };
        return idle;
    }

    private void SetRootStatus(long rootId, Func<RootScanState, RootScanState> update, ScanApplyResult? counts = null)
    {
        lock (gate)
        {
            var states = scanStatus.Roots.Select(state => state.RootId == rootId ? update(state) : state).ToArray();
            scanStatus = scanStatus with
            {
                Roots = Array.AsReadOnly(states),
                Added = scanStatus.Added + (counts?.Added ?? 0),
                Missing = scanStatus.Missing + (counts?.Missing ?? 0)
            };
        }
        ScanStatusChanged?.Invoke(this, EventArgs.Empty);
    }

    private async Task SyncServerAsync(ServerJob job, CancellationToken ct)
    {
        SetServerStatus(job.Id, state => state with { Phase = SyncPhase.Syncing, ReadItems = 0 });
        var progress = new ScanProgress(count => SetServerStatus(job.Id, state => state with { ReadItems = count }));
        var result = await servers!.SyncAsync(job.Id, progress, ct).ConfigureAwait(false);
        var phase = result.State switch
        {
            ServerState.Expired => SyncPhase.Expired,
            ServerState.Offline => SyncPhase.Offline,
            _ => SyncPhase.Done
        };
        SetServerStatus(job.Id, state => queued.Contains(job)
            ? state with { Phase = SyncPhase.Waiting, ReadItems = 0 }
            : state with { Phase = phase }, result);
        if (result.Added > 0 || result.Updated > 0 || result.Missing > 0)
            changes.Notify();
    }

    private void SetServerStatus(long id, Func<ServerSyncState, ServerSyncState> update, ServerSyncResult? counts = null)
    {
        lock (gate)
        {
            scanStatus = scanStatus with
            {
                Servers = Array.AsReadOnly(scanStatus.Servers.Select(state => state.ServerId == id ? update(state) : state).ToArray()),
                Added = scanStatus.Added + (counts?.Added ?? 0),
                Missing = scanStatus.Missing + (counts?.Missing ?? 0)
            };
        }
        ScanStatusChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed class ScanProgress(Action<int> onChecked) : IProgress<int>
    {
        public void Report(int value) => onChecked(value);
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
