using System.Collections.Concurrent;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Library;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Library;

public sealed class MediaProbeWorkerTests : IDisposable
{
    private static readonly DateTimeOffset BaseTime = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
    private readonly string directory = TestPaths.NewTempDirectory();
    private readonly SqliteDatabase database;
    private readonly SqliteLibraryRepository repository;
    private readonly SqliteMediaItemRepository mediaItems;
    private readonly SqliteWatchHistoryRepository watchHistory;
    private readonly AppDataPaths paths;

    public MediaProbeWorkerTests()
    {
        paths = new AppDataPaths(Path.Combine(directory, "appdata"));
        paths.EnsureCreated();
        database = new SqliteDatabase(paths.DatabaseFile);
        repository = new SqliteLibraryRepository(database);
        mediaItems = new SqliteMediaItemRepository(database);
        watchHistory = new SqliteWatchHistoryRepository(database);
    }

    [Fact]
    public async Task Processes_pending_items_serially()
    {
        var root = repository.AddRoot(@"D:\Media", BaseTime);
        repository.ApplyScan(root.Id, new ScanChanges([
            Scanned(@"D:\Media\One.2020.mkv", 100),
            Scanned(@"D:\Media\Two.2021.mkv", 200),
            Scanned(@"D:\Media\Three.2022.mkv", 300)
        ], []), _ => true, BaseTime);

        var prober = new FakeProber(delayMs: 30);
        var changes = new LibraryChanges();
        var notifications = 0;
        changes.Changed += (_, _) => Interlocked.Increment(ref notifications);

        using var worker = new MediaProbeWorker(repository, prober, changes, paths, new NullLog());
        worker.Start();
        await worker.WhenIdleAsync();

        Assert.Equal(1, prober.MaxConcurrency);
        Assert.Equal(3, prober.CallCount);
        Assert.Empty(repository.ListProbePending(prober.Version, 20));
        Assert.True(Volatile.Read(ref notifications) >= 1);
    }

    [Fact]
    public async Task Failure_is_recorded_and_not_retried_until_file_changes()
    {
        var root = repository.AddRoot(@"D:\Media", BaseTime);
        var path = @"D:\Media\Broken.2020.mkv";
        repository.ApplyScan(root.Id, new ScanChanges([Scanned(path, 100)], []), _ => true, BaseTime);

        var prober = new FakeProber(returnNull: true);
        using var worker = new MediaProbeWorker(repository, prober, new LibraryChanges(), paths, new NullLog());
        worker.Start();
        await worker.WhenIdleAsync();

        Assert.Equal(1, prober.CallCount);
        Assert.Empty(repository.ListProbePending(prober.Version, 20));

        repository.ApplyScan(root.Id, new ScanChanges([Scanned(path, 250)], []), _ => true, BaseTime.AddMinutes(5));
        var pending = repository.ListProbePending(prober.Version, 20);
        Assert.Single(pending);
    }

    [Fact]
    public void History_only_items_are_probed()
    {
        var watched = mediaItems.GetOrAdd(new VideoIdentity(Path.GetFullPath(@"D:\Loose\Watched.mkv"), 100, BaseTime));
        _ = mediaItems.GetOrAdd(new VideoIdentity(Path.GetFullPath(@"D:\Loose\Unwatched.mkv"), 200, BaseTime));
        watchHistory.Save(new WatchRecord(watched.Id, BaseTime.AddMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(60), false));

        var pending = repository.ListProbePending(1, 20);
        var target = Assert.Single(pending);
        Assert.Equal(watched.Id, target.MediaId);
    }

    [Fact]
    public async Task Unavailable_items_do_not_block_the_rest()
    {
        var root = repository.AddRoot(@"D:\Media", BaseTime);
        var unavailablePaths = new List<string>();
        var files = new List<ScannedFile>();
        var normalPath = @"D:\Media\Normal.2020.mkv";
        files.Add(Scanned(normalPath, 100, BaseTime));
        for (var i = 0; i < 25; i++)
        {
            var path = $@"D:\Media\Missing{i:D2}.2020.mkv";
            unavailablePaths.Add(path);
            files.Add(Scanned(path, 100 + i, BaseTime.AddSeconds(i + 1)));
        }
        repository.ApplyScan(root.Id, new ScanChanges(files, []), _ => true, BaseTime);

        var prober = new FakeProber();
        foreach (var path in unavailablePaths)
            prober.UnavailablePaths.Add(path);

        var log = new ListLog();
        using var worker = new MediaProbeWorker(repository, prober, new LibraryChanges(), paths, log);
        worker.Start();
        await worker.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        var pending = repository.ListProbePending(prober.Version, 50);
        Assert.Equal(25, pending.Count);
        Assert.DoesNotContain(pending, p => string.Equals(p.Path, normalPath, StringComparison.OrdinalIgnoreCase));
        foreach (var path in unavailablePaths)
            Assert.Equal(1, prober.CallsFor(path));
        Assert.Equal(1, prober.CallsFor(normalPath));
    }

    [Fact]
    public async Task Unavailable_items_are_tried_again_after_retry()
    {
        var root = repository.AddRoot(@"D:\Media", BaseTime);
        var path = @"D:\Media\Retry.2020.mkv";
        repository.ApplyScan(root.Id, new ScanChanges([Scanned(path, 100)], []), _ => true, BaseTime);

        var prober = new FakeProber();
        prober.UnavailablePaths.Add(path);
        using var worker = new MediaProbeWorker(repository, prober, new LibraryChanges(), paths, new NullLog());
        worker.Start();
        await worker.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(1, prober.CallsFor(path));
        Assert.Single(repository.ListProbePending(prober.Version, 20));

        prober.UnavailablePaths.Remove(path);
        worker.RetryUnavailable();
        await worker.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(2, prober.CallsFor(path));
        Assert.Empty(repository.ListProbePending(prober.Version, 20));
    }

    [Fact]
    public async Task Pausing_drops_the_running_item_and_resuming_finishes_it()
    {
        var root = repository.AddRoot(@"D:\Media", BaseTime);
        var path = @"D:\Media\Paused.2020.mkv";
        repository.ApplyScan(root.Id, new ScanChanges([Scanned(path, 100)], []), _ => true, BaseTime);

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var prober = new FakeProber { WaitGate = gate, GateOnFirstCallOnly = true };
        var log = new ListLog();
        using var worker = new MediaProbeWorker(repository, prober, new LibraryChanges(), paths, log);
        worker.Start();

        await prober.FirstStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        worker.SetPaused(true);
        worker.SetPaused(false);
        await prober.FirstCanceled.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        gate.TrySetResult();

        await worker.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        // Wait briefly in case a restart run was scheduled.
        await worker.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(2, prober.CallsFor(path));
        Assert.Empty(repository.ListProbePending(prober.Version, 20));
        Assert.Contains(log.Entries, e => e == ("probe", "paused"));
        Assert.Contains(log.Entries, e => e == ("probe", "resumed"));
    }

    [Fact]
    public async Task Nothing_starts_while_paused()
    {
        var root = repository.AddRoot(@"D:\Media", BaseTime);
        repository.ApplyScan(root.Id, new ScanChanges([Scanned(@"D:\Media\One.2020.mkv", 100)], []), _ => true, BaseTime);

        var prober = new FakeProber();
        var changes = new LibraryChanges();
        using var worker = new MediaProbeWorker(repository, prober, changes, paths, new NullLog());
        worker.SetPaused(true);
        worker.Start();
        changes.Notify();
        worker.Trigger();
        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.Equal(0, prober.CallCount);
        Assert.Single(repository.ListProbePending(prober.Version, 20));

        worker.SetPaused(false);
        await worker.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(1, prober.CallCount);
    }

    private static ScannedFile Scanned(string path, long size, DateTimeOffset? time = null) =>
        new(new MediaFileInfo(path, size, time ?? BaseTime), FileNameIdentifier.Identify(path), FileNameIdentifier.Version);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    private sealed class FakeProber(int delayMs = 0, bool returnNull = false) : IMediaProber
    {
        private readonly ConcurrentDictionary<string, int> callsByPath = new(StringComparer.OrdinalIgnoreCase);
        private int active;
        private int maxConcurrency;
        private int calls;

        public HashSet<string> UnavailablePaths { get; } = new(StringComparer.OrdinalIgnoreCase);
        public TaskCompletionSource? WaitGate { get; init; }
        public bool GateOnFirstCallOnly { get; init; }
        public TaskCompletionSource FirstStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource FirstCanceled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int Version => 1;
        public int MaxConcurrency => Volatile.Read(ref maxConcurrency);
        public int CallCount => Volatile.Read(ref calls);
        public int CallsFor(string path) => callsByPath.GetValueOrDefault(path);

        public async Task<MediaProbeResult?> ProbeAsync(string path, string frameFile, CancellationToken ct)
        {
            var callNumber = Interlocked.Increment(ref calls);
            callsByPath.AddOrUpdate(path, 1, (_, c) => c + 1);
            var current = Interlocked.Increment(ref active);
            UpdateMax(current);
            try
            {
                if (callNumber == 1)
                    FirstStarted.TrySetResult();

                if (WaitGate is not null && (!GateOnFirstCallOnly || callNumber == 1))
                {
                    try
                    {
                        await WaitGate.Task.WaitAsync(ct);
                    }
                    catch (OperationCanceledException)
                    {
                        if (callNumber == 1)
                            FirstCanceled.TrySetResult();
                        throw;
                    }
                }

                if (delayMs > 0)
                    await Task.Delay(delayMs, ct);
                if (UnavailablePaths.Contains(path))
                    throw new MediaUnavailableException();
                if (returnNull)
                    return null;
                return new MediaProbeResult(
                    new MediaTechInfo(1920, 1080, VideoDynamicRange.Sdr, "aac", 2, 1, TimeSpan.FromMinutes(42)),
                    true);
            }
            finally
            {
                Interlocked.Decrement(ref active);
            }
        }

        private void UpdateMax(int candidate)
        {
            while (true)
            {
                var current = Volatile.Read(ref maxConcurrency);
                if (candidate <= current || Interlocked.CompareExchange(ref maxConcurrency, candidate, current) == current)
                    return;
            }
        }
    }

    private sealed class NullLog : IAppLog
    {
        public void Write(string eventName, string fields) { }
    }

    private sealed class ListLog : IAppLog
    {
        private readonly ConcurrentQueue<(string Event, string Fields)> entries = new();
        public IReadOnlyList<(string Event, string Fields)> Entries => entries.ToArray();
        public void Write(string eventName, string fields) => entries.Enqueue((eventName, fields));
    }
}
