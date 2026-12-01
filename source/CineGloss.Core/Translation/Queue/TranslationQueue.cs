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

    private readonly object gate = new();
    private readonly Dictionary<string, TranslationJob> jobs = new(StringComparer.Ordinal);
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
        IRequestTraceStore? traces = null)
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
        cache = new TranslationCache(store);
        workerTask = Task.Run(WorkerLoopAsync);
    }

    public bool IsConfigured =>
        ModelProfile.TryCreate(settings.Current.Translation) is not null &&
        !string.IsNullOrWhiteSpace(secrets.Read(TranslationSecrets.ApiKey));

    public string? CurrentCacheKey(string sourceHash)
    {
        var profile = ModelProfile.TryCreate(settings.Current.Translation);
        if (profile is null)
            return null;
        var fp = CacheIdentity.Fingerprint(profile, LexiconSchema.Version);
        return CacheIdentity.CacheKey(sourceHash, fp);
    }

    public TranslationDisplay Display(string sourceHash)
    {
        var key = CurrentCacheKey(sourceHash) ?? string.Empty;
        return cache.Resolve(sourceHash, key);
    }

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

        return CurrentCacheKey(request.SourceHash) is { } key &&
               store.Find(key, RevisionState.Building) is null &&
               (request.Retranslate || store.Find(key, RevisionState.Ready) is null);
    }

    public bool SearchConsented => settings.Current.Translation.WebSearchConsented;

    public void RememberSearchConsent() => settings.Update(s =>
        s with { Translation = s.Translation with { WebSearchConsented = true } });

    public JobSnapshot? Snapshot(string mediaId)
    {
        lock (gate)
            return jobs.TryGetValue(mediaId, out var job) ? job.Snapshot : null;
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
            if (jobs.TryGetValue(request.MediaId, out var existing) && existing.IsActive)
                return;

            store.LinkMedia(request.MediaId, request.TrackId, request.SourceHash);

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
                traces);

            jobs[request.MediaId] = job;
            activeOrder.RemoveAll(j => j.MediaId == request.MediaId);
            activeOrder.Add(job);
            pending.AddLast(job);
        }

        log.Write(
            "translation.job",
            FormattableString.Invariant($"media={request.MediaId} state=queued done=0 total={request.Cues.Count}"));

        RaiseChanged(new TranslationChanged(request.MediaId, TranslationChangeKind.JobAdded, null, null));
        signal.Release();
    }

    public void Stop(string mediaId)
    {
        TranslationJob? job;
        lock (gate)
        {
            if (!jobs.TryGetValue(mediaId, out job))
                return;
            pending.Remove(job);
        }

        job.RequestStop();
    }

    public async Task<bool> StopAndWaitAsync(string mediaId, TimeSpan timeout, CancellationToken ct)
    {
        TranslationJob? job;
        lock (gate)
        {
            if (!jobs.TryGetValue(mediaId, out job) || !job.IsActive)
                return true;
        }

        var stopped = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnChanged(object? _, TranslationChanged e)
        {
            if (!string.Equals(e.MediaId, mediaId, StringComparison.Ordinal))
                return;
            lock (gate)
            {
                if (!jobs.TryGetValue(mediaId, out var current) || !current.IsActive)
                    stopped.TrySetResult(true);
            }
        }

        Changed += OnChanged;
        try
        {
            Stop(mediaId);
            lock (gate)
            {
                if (!jobs.TryGetValue(mediaId, out var current) || !current.IsActive)
                    return true;
            }

            var delayTask = Task.Delay(timeout, ct);
            var completed = await Task.WhenAny(stopped.Task, delayTask).ConfigureAwait(false);
            if (completed == stopped.Task)
                return true;

            ct.ThrowIfCancellationRequested();
            lock (gate)
                return !jobs.TryGetValue(mediaId, out var current) || !current.IsActive;
        }
        finally
        {
            Changed -= OnChanged;
        }
    }

    public void Forget(string mediaId)
    {
        bool removed;
        lock (gate)
        {
            if (!jobs.TryGetValue(mediaId, out var job) || job.IsActive)
                return;
            jobs.Remove(mediaId);
            activeOrder.RemoveAll(j => string.Equals(j.MediaId, mediaId, StringComparison.Ordinal));
            removed = true;
        }

        if (removed)
            RaiseChanged(new TranslationChanged(mediaId, TranslationChangeKind.JobRemoved, null, null));
    }

    public void RetryFailed(string mediaId) => EnqueueRetry(mediaId, null);

    public void RetryBatch(string mediaId, string label) => EnqueueRetry(mediaId, label);

    public void UpdatePosition(string mediaId, int cueIndex)
    {
        TranslationJob? job;
        lock (gate)
            jobs.TryGetValue(mediaId, out job);
        job?.UpdatePosition(cueIndex);
    }

    public VideoTranslationStatus StatusOf(string mediaId)
    {
        var snap = Snapshot(mediaId);
        if (snap is { State: JobState.Queued or JobState.PreparingContext or JobState.Running })
            return new VideoTranslationStatus(VideoTranslationState.Partial, snap.DoneCues, snap.TotalCues, IsActive: true);

        var sourceHash = store.LinkedSourceHash(mediaId);
        if (string.IsNullOrEmpty(sourceHash))
            return new VideoTranslationStatus(VideoTranslationState.NotTranslated, 0, 0, IsActive: false);

        var display = Display(sourceHash);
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

    private void EnqueueRetry(string mediaId, string? label)
    {
        TranslationJob? job;
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!jobs.TryGetValue(mediaId, out job))
                return;
            if (!job.PrepareRetry(label))
                return;
            activeOrder.RemoveAll(j => j.MediaId == mediaId);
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
            catch
            {
                // Job state handles errors internally; keep worker alive.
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
