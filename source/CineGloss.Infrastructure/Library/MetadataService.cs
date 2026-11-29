using System.Globalization;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Infrastructure.Storage;

namespace CineGloss.Infrastructure.Library;

public sealed class MetadataService(
    ILibraryRepository repository,
    IMetadataProvider provider,
    LibraryChanges changes,
    AppDataPaths paths,
    IClock clock,
    IAppLog log) : IMetadataService, IDisposable
{
    private const int MaxConcurrency = 4;

    private readonly object gate = new();
    private readonly SemaphoreSlim semaphore = new(MaxConcurrency, MaxConcurrency);
    private readonly HashSet<long> inFlight = [];
    private readonly CancellationTokenSource lifetime = new();

    private bool started;
    private bool disposed;
    private int activeCount;
    private int suppressSelfNotify;
    private TaskCompletionSource idle = CreateCompletedIdle();

    public bool IsConfigured => provider.IsConfigured;

    public void Start()
    {
        lock (gate)
        {
            if (disposed || started)
                return;
            started = true;
        }
        changes.Changed += OnLibraryChanged;
        EnqueuePending(includeFailed: true);
    }

    public void KeyChanged() => EnqueuePending(includeFailed: true);

    public Task<IReadOnlyList<MetadataCandidate>> SearchCandidatesAsync(MediaKind kind, string query, CancellationToken ct) =>
        provider.SearchAsync(kind, query, null, ct);

    public async Task RematchAsync(long titleId, MetadataCandidate candidate, CancellationToken ct)
    {
        var detail = repository.GetTitle(titleId);
        var seasons = detail?.Summary.Seasons ?? [];
        await FetchAndSaveAsync(titleId, candidate.Kind, candidate.TmdbId, seasons, isManual: true, ct);
        NotifySafely();
    }

    public async Task<string> TestConnectionAsync(CancellationToken ct)
    {
        if (!provider.IsConfigured)
            return "Key 无效";
        try
        {
            await provider.TestAsync(ct);
            return "连接成功";
        }
        catch (MetadataException ex) when (ex.Kind == MetadataErrorKind.Unauthorized)
        {
            return "Key 无效";
        }
        catch (MetadataException)
        {
            return "无法连接 TMDB";
        }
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
        EnqueuePending(includeFailed: false);
    }

    private void EnqueuePending(bool includeFailed)
    {
        if (disposed || !provider.IsConfigured)
            return;

        var targets = repository.ListMetadataPending(includeFailed);
        foreach (var target in targets)
        {
            lock (gate)
            {
                if (disposed || !inFlight.Add(target.TitleId))
                    continue;
                if (activeCount == 0)
                    idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                activeCount++;
            }
            _ = ProcessTargetAsync(target);
        }
    }

    private async Task ProcessTargetAsync(MetadataTarget target)
    {
        var acquired = false;
        try
        {
            await semaphore.WaitAsync(lifetime.Token);
            acquired = true;
            if (disposed || !provider.IsConfigured)
                return;

            var candidates = await provider.SearchAsync(target.Kind, target.Title, target.Year, lifetime.Token);
            if (candidates.Count == 0 && target.Kind == MediaKind.Movie && target.Year is not null)
                candidates = await provider.SearchAsync(target.Kind, target.Title, null, lifetime.Token);

            if (candidates.Count == 0)
            {
                repository.SetMetadataState(target.TitleId, MetadataState.Unmatched, clock.UtcNow);
                NotifySafely();
                return;
            }

            var first = candidates[0];
            await FetchAndSaveAsync(target.TitleId, target.Kind, first.TmdbId, target.Seasons, isManual: false, lifetime.Token);
            NotifySafely();
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
        }
        catch (MetadataException)
        {
            repository.SetMetadataState(target.TitleId, MetadataState.Failed, clock.UtcNow);
            NotifySafely();
        }
        catch (Exception)
        {
            log.Write("tmdb", "queue error 0");
            repository.SetMetadataState(target.TitleId, MetadataState.Failed, clock.UtcNow);
            NotifySafely();
        }
        finally
        {
            if (acquired)
                semaphore.Release();

            TaskCompletionSource? toComplete = null;
            lock (gate)
            {
                inFlight.Remove(target.TitleId);
                activeCount--;
                if (activeCount == 0)
                    toComplete = idle;
            }
            toComplete?.TrySetResult();
        }
    }

    private async Task FetchAndSaveAsync(long titleId, MediaKind kind, int tmdbId, IReadOnlyList<int> seasons,
        bool isManual, CancellationToken ct)
    {
        var metadata = await provider.GetAsync(kind, tmdbId, ct);
        var episodeNames = new List<EpisodeName>();
        if (kind == MediaKind.Tv)
        {
            foreach (var season in seasons)
            {
                try
                {
                    var names = await provider.GetSeasonAsync(tmdbId, season, ct);
                    episodeNames.AddRange(names);
                }
                catch (MetadataException ex) when (ex.Kind == MetadataErrorKind.NotFound)
                {
                }
            }
        }

        var kindSegment = kind == MediaKind.Tv ? "tv" : "movie";
        string? posterFile = null;
        if (!string.IsNullOrWhiteSpace(metadata.PosterPath))
        {
            var fileName = string.Create(CultureInfo.InvariantCulture, $"tmdb-{kindSegment}-{tmdbId}-poster.jpg");
            await provider.DownloadImageAsync(metadata.PosterPath, "w342", Path.Combine(paths.PostersDirectory, fileName), ct);
            posterFile = fileName;
        }

        string? backdropFile = null;
        if (!string.IsNullOrWhiteSpace(metadata.BackdropPath))
        {
            var fileName = string.Create(CultureInfo.InvariantCulture, $"tmdb-{kindSegment}-{tmdbId}-backdrop.jpg");
            await provider.DownloadImageAsync(metadata.BackdropPath, "w780", Path.Combine(paths.PostersDirectory, fileName), ct);
            backdropFile = fileName;
        }

        repository.SaveMetadata(titleId, metadata, episodeNames, posterFile, backdropFile, isManual, clock.UtcNow);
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
        semaphore.Dispose();
    }
}
