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

    private static ScannedFile Scanned(string path, long size) =>
        new(new MediaFileInfo(path, size, BaseTime), FileNameIdentifier.Identify(path), FileNameIdentifier.Version);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    private sealed class FakeProber(int delayMs = 0, bool returnNull = false) : IMediaProber
    {
        private int active;
        private int maxConcurrency;
        private int calls;

        public int Version => 1;
        public int MaxConcurrency => Volatile.Read(ref maxConcurrency);
        public int CallCount => Volatile.Read(ref calls);

        public async Task<MediaProbeResult?> ProbeAsync(string path, string frameFile, CancellationToken ct)
        {
            Interlocked.Increment(ref calls);
            var current = Interlocked.Increment(ref active);
            UpdateMax(current);
            try
            {
                if (delayMs > 0)
                    await Task.Delay(delayMs, ct);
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
}
