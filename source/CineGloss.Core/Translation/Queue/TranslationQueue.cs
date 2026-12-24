using CineGloss.Core.Abstractions;
using CineGloss.Core.Lexicon;
using CineGloss.Core.SeriesContext;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Batching;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Requests;
using CineGloss.Core.Translation.Tracing;

namespace CineGloss.Core.Translation.Queue;

public sealed class TranslationQueue : IDisposable
{
    private readonly IChatTransport transport;
    private readonly ITranslationStore store;
    private readonly Func<ILexicon?> lexicon;
    private readonly ISettingsStore settings;
    private readonly ISecretStore secrets;
    private readonly IDelay delay;
    private readonly IClock clock;
    private readonly IAppLog log;
    private readonly Func<double> random;
    private readonly OutputEstimator outputEstimator = new();
    private readonly TranslationCache cache;
    private readonly SeriesContextPreparer? preparer;
    private readonly ISeriesContextStore? contexts;
    private readonly IRequestTraceStore? traces;
    private readonly INetworkStatus? network;

    private readonly object gate = new();
    private readonly Dictionary<TranslationJobKey, TranslationJob> jobs = new();
    private readonly LinkedList<TranslationJob> pending = new();
    private readonly List<TranslationJob> activeOrder = [];
    private readonly SemaphoreSlim signal = new(0);
    private readonly CancellationTokenSource disposeCts = new();
    private readonly Task workerTask;
    private bool disposed;

    public TranslationQueue(
        IChatTransport transport,
        ITranslationStore store,
        Func<ILexicon?> lexicon,
        ISettingsStore settings,
        ISecretStore secrets,
        IDelay delay,
        IClock clock,
        IAppLog log,
        Func<double> random,
        SeriesContextPreparer? preparer = null,
        ISeriesContextStore? contexts = null,
        IRequestTraceStore? traces = null,
        INetworkStatus? network = null)
    {
        this.transport = transport ?? throw new ArgumentNullException(nameof(transport));
        this.store = store ?? throw new ArgumentNullException(nameof(store));
        this.lexicon = lexicon ?? throw new ArgumentNullException(nameof(lexicon));
        this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
        this.secrets = secrets ?? throw new ArgumentNullException(nameof(secrets));
        this.delay = delay ?? throw new ArgumentNullException(nameof(delay));
        this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        this.log = log ?? throw new ArgumentNullException(nameof(log));
        this.random = random ?? throw new ArgumentNullException(nameof(random));
        this.preparer = preparer;
        this.contexts = contexts;
        this.traces = traces;
        this.network = network;
        cache = new TranslationCache(store);
        workerTask = Task.Run(WorkerLoopAsync);
    }

    public bool IsConfigured =>
        ModelProfile.TryCreate(settings.Current.Translation) is not null &&
        !string.IsNullOrWhiteSpace(secrets.Read(TranslationSecrets.ApiKey));

    public string? CurrentCacheKey(string sourceHash, string referenceFingerprint)
    {
        var profile = ModelProfile.TryCreate(settings.Current.Translation);
        if (profile is null)
            return null;
        var fp = CacheIdentity.Fingerprint(profile, LexiconSchema.Version);
        return CacheIdentity.CacheKey(sourceHash, fp, referenceFingerprint);
    }

    public TranslationDisplay Display(string sourceHash, string referenceFingerprint)
    {
        var key = CurrentCacheKey(sourceHash, referenceFingerprint) ?? string.Empty;
        return cache.Resolve(sourceHash, key);
    }

    public bool HasUnfinishedRevision(string sourceHash, string referenceFingerprint) =>
        CurrentCacheKey(sourceHash, referenceFingerprint) is { } key &&
        store.Find(key, RevisionState.Building) is not null;

    public SeriesContextRecord? LockedContext(TranslationRevision? revision) =>
        revision?.Glossary is { } locked ? contexts?.Find(locked.SeriesKey, locked.Revision) : null;

    public SeriesContextRecord? PreparedContext(SeriesRequest series) =>
        contexts is null ? null : SeriesRequests.LatestReady(contexts, series);

    public bool CanSearchFor(TranslationJobRequest request)
    {
        if (preparer is null || contexts is null || request.Series is not { } series ||
            ModelProfile.TryCreate(settings.Current.Translation) is not { Provider: ChatProvider.DeepSeek } ||
            !settings.Current.Translation.WebSearch || SeriesRequests.LatestReady(contexts, series) is not null)
            return false;

        return CurrentCacheKey(request.SourceHash, request.Reference?.Fingerprint ?? "") is { } key &&
               store.Find(key, RevisionState.Building) is null &&
               (request.Retranslate || store.Find(key, RevisionState.Ready) is null);
    }

    public bool SearchConsented => settings.Current.Translation.WebSearchConsented;

    public void RememberSearchConsent() => settings.Update(s =>
        s with { Translation = s.Translation with { WebSearchConsented = true } });

    public JobSnapshot? Snapshot(TranslationJobKey key)
    {
        lock (gate)
            return jobs.TryGetValue(key, out var job) ? job.Snapshot : null;
    }

    public IReadOnlyList<JobSnapshot> ActiveJobs
    {
        get
        {
            lock (gate)
            {
                return activeOrder
                    .Where(j => j.IsActive)
                    .Select(j => j.Snapshot)
                    .ToArray();
            }
        }
    }

    public event EventHandler<TranslationChanged>? Changed;

    public void Start(TranslationJobRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        TranslationJob job;
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (jobs.TryGetValue(request.Key, out var existing) && existing.IsActive)
                return;

            store.LinkMedia(new TrackLink(request.MediaId, request.TrackId, request.TrackLabel, request.SourceHash, clock.UtcNow)
            {
                ReferenceFingerprint = request.Reference?.Fingerprint ?? "",
            });

            job = new TranslationJob(
                request,
                transport,
                store,
                lexicon,
                settings,
                secrets,
                outputEstimator,
                delay,
                clock,
                log,
                random,
                RaiseChanged,
                preparer,
                contexts,
                traces,
                network);

            jobs[request.Key] = job;
            activeOrder.RemoveAll(j => j.Key == request.Key);
            activeOrder.Add(job);
            pending.AddLast(job);
        }

        log.Write(
            "translation.job",
            FormattableString.Invariant($"media={request.MediaId} state=queued done=0 total={request.Cues.Count}"));

        RaiseChanged(new TranslationChanged(request.MediaId, TranslationChangeKind.JobAdded, null, null) { TrackId = request.TrackId });
        signal.Release();
    }

    public void Stop(TranslationJobKey key)
    {
        TranslationJob? job;
        lock (gate)
        {
            if (!jobs.TryGetValue(key, out job))
                return;
            pending.Remove(job);
        }

        job.RequestStop();
    }

    public void StopAll()
    {
        TranslationJob[] active;
        lock (gate)
        {
            pending.Clear();
            active = activeOrder.Where(j => j.IsActive).ToArray();
        }

        foreach (var job in active)
            job.RequestStop();
    }

    public async Task<bool> StopAndWaitAsync(TranslationJobKey key, TimeSpan timeout, CancellationToken ct)
    {
        TranslationJob? job;
        lock (gate)
        {
            if (!jobs.TryGetValue(key, out job) || !job.IsActive)
                return true;
        }

        var stopped = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnChanged(object? _, TranslationChanged e)
        {
            if (new TranslationJobKey(e.MediaId, e.TrackId) != key)
                return;
            lock (gate)
            {
                if (!jobs.TryGetValue(key, out var current) || !current.IsActive)
                    stopped.TrySetResult(true);
            }
        }

        Changed += OnChanged;
        try
        {
            Stop(key);
            lock (gate)
            {
                if (!jobs.TryGetValue(key, out var current) || !current.IsActive)
                    return true;
            }

            var delayTask = Task.Delay(timeout, ct);
            var completed = await Task.WhenAny(stopped.Task, delayTask).ConfigureAwait(false);
            if (completed == stopped.Task)
                return true;

            ct.ThrowIfCancellationRequested();
            lock (gate)
                return !jobs.TryGetValue(key, out var current) || !current.IsActive;
        }
        finally
        {
            Changed -= OnChanged;
        }
    }

    public void Forget(TranslationJobKey key)
    {
        bool removed;
        lock (gate)
        {
            if (!jobs.TryGetValue(key, out var job) || job.IsActive)
                return;
            jobs.Remove(key);
            activeOrder.RemoveAll(j => j.Key == key);
            removed = true;
        }

        if (removed)
            RaiseChanged(new TranslationChanged(key.MediaId, TranslationChangeKind.JobRemoved, null, null) { TrackId = key.TrackId });
    }

    public void RetryFailed(TranslationJobKey key) => EnqueueRetry(key, null);

    public void RetryBatch(TranslationJobKey key, string label) => EnqueueRetry(key, label);

    public void UpdatePosition(TranslationJobKey key, int cueIndex)
    {
        TranslationJob? job;
        lock (gate)
            jobs.TryGetValue(key, out job);
        job?.UpdatePosition(cueIndex);
    }

    public int AheadOf(TranslationJobKey key)
    {
        lock (gate)
        {
            var ahead = 0;
            foreach (var job in activeOrder)
            {
                if (!job.IsActive)
                    continue;
                if (job.Key == key)
                    return ahead;
                ahead++;
            }
            return 0;
        }
    }

    public VideoTranslationStatus TrackStatus(TranslationJobKey key, string sourceHash, string? referenceFingerprint) =>
        ActiveStatus(Snapshot(key)) ?? CachedStatus(sourceHash, referenceFingerprint ?? LinkedReferenceFingerprint(key.MediaId, key.TrackId));

    public string LinkedReferenceFingerprint(string mediaId, string trackId) =>
        store.LinkedTracks(mediaId).FirstOrDefault(link => link.TrackId == trackId)?.ReferenceFingerprint ?? "";

    public VideoTranslationStatus StatusOf(string mediaId, string? preferredTrackId)
    {
        JobSnapshot? queued = null;
        lock (gate)
        {
            foreach (var job in activeOrder)
            {
                if (job.Key.MediaId != mediaId)
                    continue;
                var snapshot = job.Snapshot;
                if (snapshot.State == JobState.Queued)
                    queued ??= snapshot;
                else if (ActiveStatus(snapshot) is { } running)
                    return running;
            }
        }
        if (ActiveStatus(queued) is { } waiting)
            return waiting;

        var links = store.LinkedTracks(mediaId);
        var link = links.FirstOrDefault(track => track.TrackId == preferredTrackId) ?? links.FirstOrDefault();
        return link is not null
            ? CachedStatus(link.SourceHash, link.ReferenceFingerprint)
            : new VideoTranslationStatus(VideoTranslationState.NotTranslated, 0, 0, IsActive: false);
    }

    private static VideoTranslationStatus? ActiveStatus(JobSnapshot? snapshot) =>
        snapshot is { State: JobState.Queued or JobState.PreparingContext or JobState.Running }
            ? new VideoTranslationStatus(VideoTranslationState.Partial, snapshot.DoneCues, snapshot.TotalCues, IsActive: true)
            {
                IsQueued = snapshot.State == JobState.Queued
            }
            : null;

    private VideoTranslationStatus CachedStatus(string sourceHash, string referenceFingerprint)
    {
        var display = Display(sourceHash, referenceFingerprint);
        if (display.Source is DisplaySource.CurrentReady or DisplaySource.OldConfig && display.Revision is { } readyRev)
            return new VideoTranslationStatus(VideoTranslationState.Translated, readyRev.CueCount, readyRev.CueCount, IsActive: false);

        if (display.Source == DisplaySource.Partial && display.Revision is { } partialRev)
        {
            var done = display.Results.Count;
            var total = partialRev.CueCount;
            var state = done <= 0
                ? VideoTranslationState.NotTranslated
                : (total > 0 && done >= total ? VideoTranslationState.Translated : VideoTranslationState.Partial);
            return new VideoTranslationStatus(state, done, total, IsActive: false);
        }

        return new VideoTranslationStatus(VideoTranslationState.NotTranslated, 0, 0, IsActive: false);
    }

    public int PlanFullTrackBatchCount(IReadOnlyList<Cue> cues, int startCue = 0)
    {
        if (cues.Count == 0)
            return 0;
        var ts = settings.Current.Translation;
        var profile = ModelProfile.TryCreate(ts);
        var contextTokens = profile?.ContextTokens ?? Math.Max(4096, ts.ContextTokens);
        var maxOutputTokens = profile?.MaxOutputTokens ?? Math.Clamp(ts.MaxOutputTokens, 256, contextTokens);
        var reserve = ReasoningEfforts.ReserveTokens(profile?.ReasoningEffort ?? ts.ReasoningEffort);
        var fp = profile is not null ? CacheIdentity.Fingerprint(profile, LexiconSchema.Version) : string.Empty;
        var qOut = string.IsNullOrEmpty(fp) ? TokenEstimator.InitialOutputPerCue : outputEstimator.PerCue(fp);
        var limits = new BatchLimits(ts.FirstBatchSize, ts.BatchSize, ts.ContextCues, contextTokens, maxOutputTokens, reserve, qOut);
        var fixedInput = (TranslationPrompt.System.Length + 3) / 4 + 64;
        var rows = BatchPlanner.Plan(cues, new HashSet<int>(), startCue, limits, fixedInput);
        var count = 0;
        foreach (var row in rows)
        {
            if (row.Kind == TranslationRowKind.Batch)
                count++;
        }
        return count;
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
                return;
            disposed = true;
            pending.Clear();
        }

        disposeCts.Cancel();
        try { workerTask.Wait(TimeSpan.FromSeconds(5)); } catch { }
        disposeCts.Dispose();
        signal.Dispose();
    }

    private void EnqueueRetry(TranslationJobKey key, string? label)
    {
        TranslationJob? job;
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!jobs.TryGetValue(key, out job))
                return;
            if (!job.PrepareRetry(label))
                return;
            activeOrder.RemoveAll(j => j.Key == key);
            activeOrder.Add(job);
            pending.AddLast(job);
        }

        signal.Release();
    }

    private async Task WorkerLoopAsync()
    {
        while (true)
        {
            try
            {
                await signal.WaitAsync(disposeCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            TranslationJob? next;
            lock (gate)
            {
                if (pending.First is null)
                    continue;
                next = pending.First.Value;
                pending.RemoveFirst();
            }

            if (!next.IsActive)
                continue;

            try
            {
                await next.RunAsync(disposeCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (disposeCts.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                log.Write("translation.worker", $"error={ex.GetType().Name}");
                // Job state handles expected errors internally; keep worker alive.
            }
            finally
            {
                lock (gate)
                {
                    if (!next.IsActive)
                        activeOrder.Remove(next);
                }
            }
        }
    }

    private void RaiseChanged(TranslationChanged change) => Changed?.Invoke(this, change);
}
