using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Infrastructure.Library;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Library;

public sealed class LibraryServiceTests : IDisposable
{
    private static readonly DateTimeOffset BaseTime = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
    private readonly string directory = TestPaths.NewTempDirectory();
    private readonly SqliteDatabase database;
    private readonly SqliteLibraryRepository repository;

    public LibraryServiceTests()
    {
        database = new SqliteDatabase(Path.Combine(directory, "service.db"));
        repository = new SqliteLibraryRepository(database);
    }

    [Fact]
    public async Task Rescan_queues_roots_and_online_servers()
    {
        var root = repository.AddRoot(directory, BaseTime);
        var serverRepository = new SqliteMediaServerRepository(database);
        long AddServer(string id) => serverRepository.Upsert(
            new(new(ServerKind.Jellyfin, "http://nas.invalid", id, id, "12.4"), "u", "User", "fake"), BaseTime).Id;
        var online = AddServer("online");
        serverRepository.SetState(AddServer("expired"), ServerState.Expired, BaseTime);
        var runner = new ScanServer();
        var scanner = new LibraryScanner(repository, new FileNameMediaIdentifier(), new FixedClock(BaseTime), SystemLocalFileAccess.Instance);
        using var service = new LibraryService(repository, scanner, new LibraryChanges(), new ManualDelay(), new NullLog(),
            _ => new FakeWatcher(), runner, serverRepository);
        var phases = new List<SyncPhase>();
        service.ScanStatusChanged += (_, _) =>
        {
            if (service.ScanStatus.Servers.SingleOrDefault() is { } status)
                phases.Add(status.Phase);
        };
        service.RescanAll();
        await service.WhenIdleAsync();
        Assert.Equal([online], runner.Id is { } id ? new[] { id } : []);
        Assert.Equal(RootScanPhase.Done, Assert.Single(service.ScanStatus.Roots, state => state.RootId == root.Id).Phase);
        Assert.Equal([SyncPhase.Waiting, SyncPhase.Syncing, SyncPhase.Done], phases.Distinct());
        Assert.Equal(1, service.ScanStatus.Added);
    }

    private sealed class ScanServer : IServerSyncRunner
    {
        public long? Id { get; private set; }
        public Task<ServerSyncResult> SyncAsync(long serverRowId, IProgress<int> readItems, CancellationToken ct)
        {
            Id = serverRowId;
            readItems.Report(1);
            return Task.FromResult(new ServerSyncResult(ServerState.Online, 1, 0, 0));
        }
    }

    [Fact]
    public async Task Add_folder_scans_and_notifies()
    {
        var mediaDir = Path.Combine(directory, "media");
        Directory.CreateDirectory(mediaDir);
        File.WriteAllText(Path.Combine(mediaDir, "Alpha.2020.mkv"), "");

        var changes = new LibraryChanges();
        var notifications = 0;
        changes.Changed += (_, _) => Interlocked.Increment(ref notifications);

        var scanner = new LibraryScanner(repository, new FileNameMediaIdentifier(), new FixedClock(BaseTime), SystemLocalFileAccess.Instance);
        using var service = new LibraryService(repository, scanner, changes, new ManualDelay(), new NullLog(), _ => new FakeWatcher());

        service.AddFolder(mediaDir);
        await service.WhenIdleAsync();

        Assert.True(Volatile.Read(ref notifications) >= 1);
        Assert.Contains(service.Roots, r => string.Equals(r.Path, Path.GetFullPath(mediaDir), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Watcher_events_are_debounced_into_one_scan()
    {
        var mediaDir = Path.Combine(directory, "media");
        Directory.CreateDirectory(mediaDir);
        File.WriteAllText(Path.Combine(mediaDir, "Alpha.2020.mkv"), "");

        var watcher = new FakeWatcher();
        var delay = new ManualDelay();
        var countingRepo = new CountingLibraryRepository(repository);
        var scanner = new LibraryScanner(countingRepo, new FileNameMediaIdentifier(), new FixedClock(BaseTime), SystemLocalFileAccess.Instance);
        using var service = new LibraryService(countingRepo, scanner, new LibraryChanges(), delay, new NullLog(), _ => watcher);

        service.AddFolder(mediaDir);
        await service.WhenIdleAsync();
        countingRepo.ResetScanCount();

        for (var i = 0; i < 5; i++)
            watcher.RaiseChanged();

        delay.CompleteLatest();
        await service.WhenIdleAsync();

        Assert.Equal(1, countingRepo.ScanCount);
    }

    [Fact]
    public async Task Overflow_rescans_immediately()
    {
        var mediaDir = Path.Combine(directory, "media");
        Directory.CreateDirectory(mediaDir);

        var watcher = new FakeWatcher();
        var delay = new ManualDelay();
        var countingRepo = new CountingLibraryRepository(repository);
        var scanner = new LibraryScanner(countingRepo, new FileNameMediaIdentifier(), new FixedClock(BaseTime), SystemLocalFileAccess.Instance);
        using var service = new LibraryService(countingRepo, scanner, new LibraryChanges(), delay, new NullLog(), _ => watcher);

        service.AddFolder(mediaDir);
        await service.WhenIdleAsync();
        countingRepo.ResetScanCount();

        watcher.RaiseOverflowed();
        await service.WhenIdleAsync();

        Assert.Equal(1, countingRepo.ScanCount);
        Assert.Equal(0, delay.PendingCount);
    }

    [Fact]
    public async Task Queued_scans_for_same_root_are_merged()
    {
        var mediaDir = Path.Combine(directory, "media");
        Directory.CreateDirectory(mediaDir);
        File.WriteAllText(Path.Combine(mediaDir, "Alpha.2020.mkv"), "");

        var firstScanStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirstScan = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blockingIdentifier = new BlockingIdentifier(firstScanStarted, releaseFirstScan);
        var countingRepo = new CountingLibraryRepository(repository);
        var scanner = new LibraryScanner(countingRepo, blockingIdentifier, new FixedClock(BaseTime), SystemLocalFileAccess.Instance);
        using var service = new LibraryService(countingRepo, scanner, new LibraryChanges(), new ManualDelay(), new NullLog(), _ => new FakeWatcher());

        service.AddFolder(mediaDir);
        await firstScanStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        service.RescanAll();
        service.RescanAll();
        service.RescanAll();

        releaseFirstScan.TrySetResult();
        await service.WhenIdleAsync();

        Assert.Equal(2, countingRepo.ScanCount);
    }

    [Fact]
    public async Task Scan_status_tracks_a_round()
    {
        var mediaDir = Path.Combine(directory, "media");
        Directory.CreateDirectory(mediaDir);
        File.WriteAllText(Path.Combine(mediaDir, "Alpha.2020.mkv"), "");
        var online = repository.AddRoot(mediaDir, BaseTime);
        var offline = repository.AddRoot(Path.Combine(directory, "offline"), BaseTime);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var changes = new LibraryChanges();
        var contentNotifications = 0;
        changes.Changed += (_, _) => Interlocked.Increment(ref contentNotifications);
        var scanner = new LibraryScanner(repository, new BlockingIdentifier(started, release), new FixedClock(BaseTime), SystemLocalFileAccess.Instance);
        using var service = new LibraryService(repository, scanner, changes, new ManualDelay(), new NullLog(), _ => new FakeWatcher());
        var statusNotifications = 0;
        service.ScanStatusChanged += (_, _) => Interlocked.Increment(ref statusNotifications);

        service.Start();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        var scanning = service.ScanStatus;
        release.TrySetResult();
        await service.WhenIdleAsync();

        Assert.True(scanning.IsScanning);
        Assert.Collection(scanning.Roots,
            root => Assert.Equal((online.Id, RootScanPhase.Scanning, 1), (root.RootId, root.Phase, root.CheckedFiles)),
            root => Assert.Equal((offline.Id, RootScanPhase.Waiting), (root.RootId, root.Phase)));
        var finished = service.ScanStatus;
        Assert.False(finished.IsScanning);
        Assert.Equal(1, finished.Added);
        Assert.Equal(0, finished.Missing);
        Assert.Equal([RootScanPhase.Done, RootScanPhase.Offline], finished.Roots.Select(root => root.Phase));
        Assert.True(statusNotifications > 2);
        Assert.Equal(2, contentNotifications);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    private sealed class FakeWatcher : ILibraryWatcher
    {
        public event EventHandler? Changed;
        public event EventHandler? Overflowed;
        public void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
        public void RaiseOverflowed() => Overflowed?.Invoke(this, EventArgs.Empty);
        public void Dispose() { }
    }

    private sealed class ManualDelay : IDelay
    {
        private readonly object gate = new();
        private readonly List<(TaskCompletionSource Tcs, CancellationToken Token)> pending = [];

        public int PendingCount
        {
            get { lock (gate) return pending.Count; }
        }

        public Task DelayAsync(TimeSpan delay, CancellationToken ct)
        {
            var tcs = new TaskCompletionSource();
            ct.Register(() => tcs.TrySetCanceled(ct));
            lock (gate)
                pending.Add((tcs, ct));
            return tcs.Task;
        }

        public void CompleteLatest()
        {
            TaskCompletionSource? latest;
            lock (gate)
                latest = pending.LastOrDefault(p => !p.Token.IsCancellationRequested).Tcs;
            latest?.TrySetResult();
        }
    }

    private sealed class BlockingIdentifier(TaskCompletionSource started, TaskCompletionSource release) : IMediaIdentifier
    {
        private int count;
        public int Version => FileNameIdentifier.Version;

        public async ValueTask<MediaIdentification?> IdentifyAsync(MediaFileInfo file, CancellationToken ct)
        {
            if (Interlocked.Increment(ref count) == 1)
            {
                started.TrySetResult();
                await release.Task;
            }
            return FileNameIdentifier.Identify(file.Path);
        }
    }

    private sealed class CountingLibraryRepository(ILibraryRepository inner) : ILibraryRepository
    {
        private int scanCount;
        public int ScanCount => Volatile.Read(ref scanCount);
        public void ResetScanCount() => Interlocked.Exchange(ref scanCount, 0);

        public IReadOnlyList<LibraryRoot> ListRoots() => inner.ListRoots();
        public LibraryRoot AddRoot(string path, DateTimeOffset addedUtc) => inner.AddRoot(path, addedUtc);
        public void RemoveRoot(long rootId) => inner.RemoveRoot(rootId);
        public IReadOnlyList<IndexedFile> ListFiles(long rootId) => inner.ListFiles(rootId);
        public ScanApplyResult ApplyScan(long rootId, ScanChanges changes, Func<string, bool> fileExists, DateTimeOffset scannedUtc)
        {
            Interlocked.Increment(ref scanCount);
            return inner.ApplyScan(rootId, changes, fileExists, scannedUtc);
        }
        public IReadOnlyList<LibraryTitleSummary> ListTitles(MediaKind kind) => inner.ListTitles(kind);
        public LibraryTitleDetail? GetTitle(long titleId) => inner.GetTitle(titleId);
        public void SetPreferredSource(long titleId, string? source) => inner.SetPreferredSource(titleId, source);
        public IReadOnlyList<ProbeTarget> ListProbePending(int version, int limit) => inner.ListProbePending(version, limit);
        public void SaveProbe(string mediaId, MediaTechInfo? tech, string? frameFile, int version) =>
            inner.SaveProbe(mediaId, tech, frameFile, version);
        public IReadOnlyList<MetadataTarget> ListMetadataPending(bool includeFailed) => inner.ListMetadataPending(includeFailed);
        public void SaveMetadata(long titleId, MediaMetadata metadata, IReadOnlyList<EpisodeName> episodes,
            MetadataImages images, bool isManual, DateTimeOffset utc) =>
            inner.SaveMetadata(titleId, metadata, episodes, images, isManual, utc);
        public void SetMetadataState(long titleId, MetadataState state, DateTimeOffset utc) =>
            inner.SetMetadataState(titleId, state, utc);
        public IReadOnlyList<LibraryTitleSummary> Search(string text, int limit) => inner.Search(text, limit);
    }

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }

    private sealed class NullLog : IAppLog
    {
        public void Write(string eventName, string fields) { }
    }
}
