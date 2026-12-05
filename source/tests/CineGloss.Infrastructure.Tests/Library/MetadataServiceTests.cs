using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Library;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Library;

public sealed class MetadataServiceTests : IDisposable
{
    private static readonly DateTimeOffset BaseTime = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
    private readonly string directory = TestPaths.NewTempDirectory();
    private readonly AppDataPaths paths;
    private readonly SqliteDatabase database;
    private readonly SqliteLibraryRepository repository;
    private readonly SqliteWatchHistoryRepository watchHistory;
    private readonly SqliteTranslationStore translations;

    public MetadataServiceTests()
    {
        paths = new AppDataPaths(Path.Combine(directory, "appdata"));
        paths.EnsureCreated();
        database = new SqliteDatabase(paths.DatabaseFile);
        repository = new SqliteLibraryRepository(database);
        watchHistory = new SqliteWatchHistoryRepository(database);
        translations = new SqliteTranslationStore(database);
    }

    [Fact]
    public async Task Matches_pending_titles_with_at_most_four_requests()
    {
        var root = repository.AddRoot(@"D:\Movies", BaseTime);
        var files = Enumerable.Range(1, 10)
            .Select(i => Scanned($@"D:\Movies\Movie.{i}.2020.mkv", i * 100))
            .ToArray();
        repository.ApplyScan(root.Id, new ScanChanges(files, []), _ => true, BaseTime);

        var provider = new FakeProvider(delayMs: 30);
        using var service = new MetadataService(repository, provider, new LibraryChanges(), paths, new FixedClock(BaseTime), new NullLog());
        service.Start();
        await service.WhenIdleAsync();

        Assert.InRange(provider.MaxConcurrency, 1, 4);
        var movies = repository.ListTitles(MediaKind.Movie);
        Assert.Equal(10, movies.Count);
        Assert.All(movies, m =>
        {
            Assert.True(m.IsMatched);
            Assert.StartsWith("tmdb-movie-", m.PosterFile);
            Assert.EndsWith("-poster.jpg", m.PosterFile);
        });
    }

    [Fact]
    public async Task Saves_logo_backdrop_and_cast_photos()
    {
        var root = repository.AddRoot(@"D:\Movies", BaseTime);
        repository.ApplyScan(root.Id, new ScanChanges([Scanned(@"D:\Movies\Alpha.2020.mkv", 100)], []), _ => true, BaseTime);

        var provider = new FakeProvider();
        using var service = new MetadataService(repository, provider, new LibraryChanges(), paths, new FixedClock(BaseTime), new NullLog());
        service.Start();
        await service.WhenIdleAsync();

        var summary = Assert.Single(repository.ListTitles(MediaKind.Movie));
        var detail = repository.GetTitle(summary.Id)!;
        var id = detail.TmdbId;
        Assert.Contains($"w1280 tmdb-movie-{id}-backdrop.jpg", provider.Downloads);
        Assert.Contains($"original tmdb-movie-{id}-logo.png", provider.Downloads);
        Assert.Contains("w185 tmdb-person-7.jpg", provider.Downloads);
        Assert.Equal($"tmdb-movie-{id}-logo.png", detail.LogoFile);
        Assert.Equal("A line.", detail.TaglineEn);
        Assert.Equal(["导演"], detail.Directors);
        Assert.Equal("tmdb-person-7.jpg", detail.Cast[0].ProfileFile);
        Assert.Null(detail.Cast[1].ProfileFile);
    }

    [Fact]
    public async Task Refreshes_matched_titles_saved_by_an_older_version_by_id()
    {
        var root = repository.AddRoot(@"D:\Movies", BaseTime);
        repository.ApplyScan(root.Id, new ScanChanges([Scanned(@"D:\Movies\Alpha.2020.mkv", 100)], []), _ => true, BaseTime);
        var titleId = Assert.Single(repository.ListTitles(MediaKind.Movie)).Id;
        repository.SaveMetadata(titleId, new MediaMetadata(MediaKind.Movie, 555, "旧资料", null, null, null, [], null, null, null,
            null, null, []), [], new MetadataImages(null, null, null), isManual: true, BaseTime);
        using (var connection = database.OpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "UPDATE library_title SET metadata_version = 1";
            command.ExecuteNonQuery();
        }

        var provider = new FakeProvider();
        using var service = new MetadataService(repository, provider, new LibraryChanges(), paths, new FixedClock(BaseTime), new NullLog());
        service.Start();
        await service.WhenIdleAsync();

        Assert.Equal(0, provider.SearchCalls);
        Assert.Equal(1, provider.GetCalls);
        var detail = repository.GetTitle(titleId)!;
        Assert.Equal(555, detail.TmdbId);
        Assert.Equal("TMDB-555", detail.Summary.Title);
        Assert.Empty(repository.ListMetadataPending(includeFailed: true));
    }

    [Fact]
    public async Task Merges_requests_for_same_title()
    {
        var root = repository.AddRoot(@"D:\Movies", BaseTime);
        repository.ApplyScan(root.Id, new ScanChanges([Scanned(@"D:\Movies\Alpha.2020.mkv", 100)], []), _ => true, BaseTime);

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var provider = new FakeProvider(onSearchStarted: () => started.TrySetResult(), waitGate: gate.Task);
        var changes = new LibraryChanges();
        using var service = new MetadataService(repository, provider, changes, paths, new FixedClock(BaseTime), new NullLog());

        service.Start();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        service.KeyChanged();
        changes.Notify();
        gate.TrySetResult();
        await service.WhenIdleAsync();

        Assert.Equal(1, provider.SearchCalls);
    }

    [Fact]
    public async Task Movie_search_retries_without_year()
    {
        var root = repository.AddRoot(@"D:\Movies", BaseTime);
        repository.ApplyScan(root.Id, new ScanChanges([Scanned(@"D:\Movies\Alpha.Movie.2019.mkv", 100)], []), _ => true, BaseTime);

        var provider = new FakeProvider(emptyWhenYearPresent: true);
        using var service = new MetadataService(repository, provider, new LibraryChanges(), paths, new FixedClock(BaseTime), new NullLog());
        service.Start();
        await service.WhenIdleAsync();

        Assert.Equal(2, provider.SearchCalls);
        Assert.True(Assert.Single(repository.ListTitles(MediaKind.Movie)).IsMatched);
    }

    [Fact]
    public async Task No_result_marks_unmatched()
    {
        var root = repository.AddRoot(@"D:\Movies", BaseTime);
        repository.ApplyScan(root.Id, new ScanChanges([Scanned(@"D:\Movies\Unknown.2019.mkv", 100)], []), _ => true, BaseTime);

        var provider = new FakeProvider(alwaysEmpty: true);
        using var service = new MetadataService(repository, provider, new LibraryChanges(), paths, new FixedClock(BaseTime), new NullLog());
        service.Start();
        await service.WhenIdleAsync();

        Assert.Equal(2, provider.SearchCalls);
        service.KeyChanged();
        await service.WhenIdleAsync();
        Assert.Equal(2, provider.SearchCalls);
    }

    [Fact]
    public async Task Failure_marks_failed_and_retries_on_start()
    {
        var root = repository.AddRoot(@"D:\Movies", BaseTime);
        repository.ApplyScan(root.Id, new ScanChanges([Scanned(@"D:\Movies\Alpha.2019.mkv", 100)], []), _ => true, BaseTime);

        var failingProvider = new FakeProvider(throwNetwork: true);
        using (var first = new MetadataService(repository, failingProvider, new LibraryChanges(), paths, new FixedClock(BaseTime), new NullLog()))
        {
            first.Start();
            await first.WhenIdleAsync();
        }
        Assert.Empty(repository.ListMetadataPending(includeFailed: false));
        Assert.Single(repository.ListMetadataPending(includeFailed: true));

        var okProvider = new FakeProvider();
        using var second = new MetadataService(repository, okProvider, new LibraryChanges(), paths, new FixedClock(BaseTime), new NullLog());
        second.Start();
        await second.WhenIdleAsync();

        Assert.Equal(1, okProvider.SearchCalls);
        Assert.True(Assert.Single(repository.ListTitles(MediaKind.Movie)).IsMatched);
    }

    [Fact]
    public async Task Tv_fetches_names_for_local_seasons_only()
    {
        var root = repository.AddRoot(@"D:\TV", BaseTime);
        repository.ApplyScan(root.Id, new ScanChanges([Scanned(@"D:\TV\Sample.Show.S05E02.mkv", 100)], []), _ => true, BaseTime);

        var provider = new FakeProvider();
        using var service = new MetadataService(repository, provider, new LibraryChanges(), paths, new FixedClock(BaseTime), new NullLog());
        service.Start();
        await service.WhenIdleAsync();

        Assert.Equal([5], provider.RequestedSeasons);
    }

    [Fact]
    public async Task Without_key_sends_nothing()
    {
        var root = repository.AddRoot(@"D:\Movies", BaseTime);
        repository.ApplyScan(root.Id, new ScanChanges([Scanned(@"D:\Movies\Alpha.2019.mkv", 100)], []), _ => true, BaseTime);

        var provider = new FakeProvider(configured: false);
        using var service = new MetadataService(repository, provider, new LibraryChanges(), paths, new FixedClock(BaseTime), new NullLog());
        service.Start();
        service.KeyChanged();
        await service.WhenIdleAsync();

        Assert.Equal(0, provider.SearchCalls);
        Assert.Single(repository.ListMetadataPending(includeFailed: false));
    }

    [Fact]
    public async Task Rematch_keeps_media_ids_and_history()
    {
        var root = repository.AddRoot(@"D:\TV", BaseTime);
        repository.ApplyScan(root.Id, new ScanChanges([Scanned(@"D:\TV\Sample.Show.S05E02.mkv", 100)], []), _ => true, BaseTime);
        var mediaId = Assert.Single(repository.ListFiles(root.Id)).MediaId;
        var titleId = Assert.Single(repository.ListTitles(MediaKind.Tv)).Id;
        var watch = new WatchRecord(mediaId, BaseTime.AddMinutes(5), TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(55), false);
        watchHistory.Save(watch);
        translations.LinkMedia(new(mediaId, "1", "", "hash-abc", DateTimeOffset.UnixEpoch));

        var provider = new FakeProvider();
        using var service = new MetadataService(repository, provider, new LibraryChanges(), paths, new FixedClock(BaseTime), new NullLog());
        await service.RematchAsync(titleId, new MetadataCandidate(MediaKind.Tv, 999, "改选剧集", "Rematched Show", 2015, "/p.jpg"),
            TestContext.Current.CancellationToken);

        var detail = repository.GetTitle(titleId);
        Assert.NotNull(detail);
        Assert.Equal(999, detail.TmdbId);
        Assert.Equal("TMDB-999", detail.Summary.Title);
        Assert.Equal(mediaId, Assert.Single(detail.Files).MediaId);
        Assert.Equal(watch, watchHistory.Find(mediaId));
        Assert.Equal("hash-abc", Assert.Single(translations.LinkedTracks(mediaId)).SourceHash);
    }

    private static ScannedFile Scanned(string path, long size) =>
        new(new MediaFileInfo(path, size, BaseTime), FileNameIdentifier.Identify(path), FileNameIdentifier.Version);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    private sealed class FakeProvider(
        bool configured = true,
        int delayMs = 0,
        bool emptyWhenYearPresent = false,
        bool alwaysEmpty = false,
        bool throwNetwork = false,
        Action? onSearchStarted = null,
        Task? waitGate = null) : IMetadataProvider
    {
        private int active;
        private int maxConcurrency;
        private int searchCalls;
        private int nextId = 100;
        private readonly List<int> requestedSeasons = [];
        private readonly List<string> downloads = [];
        private int getCalls;

        public bool IsConfigured => configured;
        public int MaxConcurrency => Volatile.Read(ref maxConcurrency);
        public int SearchCalls => Volatile.Read(ref searchCalls);
        public IReadOnlyList<int> RequestedSeasons { get { lock (requestedSeasons) return [.. requestedSeasons]; } }
        public IReadOnlyList<string> Downloads { get { lock (downloads) return [.. downloads]; } }
        public int GetCalls => Volatile.Read(ref getCalls);

        public async Task<IReadOnlyList<MetadataCandidate>> SearchAsync(MediaKind kind, string query, int? year, CancellationToken ct)
        {
            Interlocked.Increment(ref searchCalls);
            onSearchStarted?.Invoke();
            var current = Interlocked.Increment(ref active);
            UpdateMax(current);
            try
            {
                if (waitGate is not null)
                    await waitGate;
                if (delayMs > 0)
                    await Task.Delay(delayMs, ct);
                if (throwNetwork)
                    throw new MetadataException(MetadataErrorKind.Network);
                if (alwaysEmpty || (emptyWhenYearPresent && year is not null))
                    return [];
                var id = Interlocked.Increment(ref nextId);
                return [new MetadataCandidate(kind, id, $"TMDB-{id}", query, year ?? 2020, "/poster.jpg")];
            }
            finally
            {
                Interlocked.Decrement(ref active);
            }
        }

        public Task<MediaMetadata> GetAsync(MediaKind kind, int tmdbId, CancellationToken ct)
        {
            Interlocked.Increment(ref getCalls);
            return Task.FromResult(new MediaMetadata(kind, tmdbId, $"TMDB-{tmdbId}", $"Orig-{tmdbId}", "简介", 8.5,
                ["剧情"], "2020-01-01", kind == MediaKind.Movie ? 120 : null, kind == MediaKind.Tv ? 5 : null,
                "/poster.jpg", "/backdrop.jpg", ["Char A"])
            {
                LogoPath = "/logo.png",
                TaglineEn = "A line.",
                Directors = ["导演"],
                Cast = [new CastMember(7, "演员", "Role", "/p7.jpg"), new CastMember(8, "无头像", null, null)]
            });
        }

        public Task<IReadOnlyList<EpisodeName>> GetSeasonAsync(int tvId, int season, CancellationToken ct)
        {
            lock (requestedSeasons) requestedSeasons.Add(season);
            return Task.FromResult<IReadOnlyList<EpisodeName>>([new EpisodeName(season, 2, "第二集")]);
        }

        public Task DownloadImageAsync(string imagePath, string size, string destinationFile, CancellationToken ct)
        {
            lock (downloads) downloads.Add($"{size} {Path.GetFileName(destinationFile)}");
            Directory.CreateDirectory(Path.GetDirectoryName(destinationFile)!);
            File.WriteAllBytes(destinationFile, [0xFF, 0xD8, 0xFF, 0xD9]);
            return Task.CompletedTask;
        }

        public Task TestAsync(CancellationToken ct) => Task.CompletedTask;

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

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }

    private sealed class NullLog : IAppLog
    {
        public void Write(string eventName, string fields) { }
    }
}
