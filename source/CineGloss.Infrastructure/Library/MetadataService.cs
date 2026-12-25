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

    public Task RematchAsync(long titleId, MetadataCandidate candidate, CancellationToken ct) =>
        Task.Run(async () =>
        {
            var detail = repository.GetTitle(titleId);
            var seasons = detail?.Summary.Seasons ?? [];
            await FetchAndSaveAsync(titleId, candidate.Kind, candidate.TmdbId, seasons, isManual: true, ct);
            NotifySafely();
        }, ct);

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
            _ = Task.Run(() => ProcessTargetAsync(target));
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

            if (target.TmdbId is { } knownId)
            {
                await RefreshAsync(target, knownId);
                return;
            }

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

    /// <summary>Fetches a matched title again by its TMDB ID after <see cref="MetadataVersion.Current"/> changed.
    /// A failure keeps the saved metadata and state; the title is tried again on the next start.</summary>
    private async Task RefreshAsync(MetadataTarget target, int tmdbId)
    {
        try
        {
            await FetchAndSaveAsync(target.TitleId, target.Kind, tmdbId, target.Seasons, target.IsManual, lifetime.Token);
            NotifySafely();
        }
        catch (MetadataException ex)
        {
            log.Write("tmdb", "refresh " + ex.Kind);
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
        var posterFile = await DownloadAsync(metadata.PosterPath, "w342",
            string.Create(CultureInfo.InvariantCulture, $"tmdb-{kindSegment}-{tmdbId}-poster.jpg"), ct);
        var backdropFile = await DownloadAsync(metadata.BackdropPath, "w1280",
            string.Create(CultureInfo.InvariantCulture, $"tmdb-{kindSegment}-{tmdbId}-backdrop.jpg"), ct);
        var logoFile = await DownloadAsync(metadata.LogoPath, "original",
            string.Create(CultureInfo.InvariantCulture, $"tmdb-{kindSegment}-{tmdbId}-logo.png"), ct);

        // Profile photos are keyed by person, so a person in several titles is downloaded once.
        var cast = new List<CastMember>(metadata.Cast.Count);
        foreach (var member in metadata.Cast)
        {
            var fileName = string.Create(CultureInfo.InvariantCulture, $"tmdb-person-{member.PersonId}.jpg");
            string? profileFile;
            try
            {
                profileFile = File.Exists(Path.Combine(paths.PostersDirectory, fileName))
                    ? fileName
                    : await DownloadAsync(member.ProfilePath, "w185", fileName, ct);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or MetadataException)
            {
                // A photo is optional: another title may be writing the same person's file, or the request failed.
                profileFile = null;
            }
            cast.Add(member with { ProfileFile = profileFile });
        }

        repository.SaveMetadata(titleId, metadata with { Cast = cast }, episodeNames,
            new MetadataImages(posterFile, backdropFile, logoFile), isManual, clock.UtcNow);
    }

    /// <summary>Downloads one TMDB image into the posters folder; returns the file name, or null when there is no image.
    /// A missing image (404) is not an error for the title.</summary>
    private async Task<string?> DownloadAsync(string? imagePath, string size, string fileName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
            return null;
        try
        {
            await provider.DownloadImageAsync(imagePath, size, Path.Combine(paths.PostersDirectory, fileName), ct);
            return fileName;
        }
        catch (MetadataException ex) when (ex.Kind == MetadataErrorKind.NotFound)
        {
            return null;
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
        semaphore.Dispose();
    }
}
