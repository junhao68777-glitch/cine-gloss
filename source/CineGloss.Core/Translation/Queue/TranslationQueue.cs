using CineGloss.Core.Abstractions;
using CineGloss.Core.Lexicon;
using CineGloss.Core.Translation.Batching;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Chat;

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
        Func<double> random)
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
                RaiseChanged);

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

    public void RetryFailed(string mediaId) => EnqueueRetry(mediaId, null);

    public void RetryBatch(string mediaId, string label) => EnqueueRetry(mediaId, label);

    public void UpdatePosition(string mediaId, int cueIndex)
    {
        TranslationJob? job;
        lock (gate)
            jobs.TryGetValue(mediaId, out job);
        job?.UpdatePosition(cueIndex);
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
