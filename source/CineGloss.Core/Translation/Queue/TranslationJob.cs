using System.Diagnostics;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Lexicon;
using CineGloss.Core.SeriesContext;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Batching;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Requests;
using CineGloss.Core.Translation.Running;
using CineGloss.Core.Translation.Tracing;
using CineGloss.Core.Translation.Validation;

namespace CineGloss.Core.Translation.Queue;

internal sealed class TranslationJob
{
    private const int MaxConcurrentBatches = 2;

    private readonly TranslationJobRequest request;
    private readonly IChatTransport transport;
    private readonly ITranslationStore store;
    private readonly Func<ILexicon?> lexiconProvider;
    private readonly ISettingsStore settingsStore;
    private readonly ISecretStore secrets;
    private readonly OutputEstimator outputEstimator;
    private readonly IDelay delay;
    private readonly IClock clock;
    private readonly IAppLog log;
    private readonly Func<double> random;
    private readonly Action<TranslationChanged> notify;
    private readonly SeriesContextPreparer? preparer;
    private readonly ISeriesContextStore? contexts;
    private readonly IRequestTraceStore? traces;
    private readonly INetworkStatus? network;

    private readonly object gate = new();
    private readonly List<MutableRow> rows = [];
    private readonly HashSet<int> doneCues = [];
    private readonly Stopwatch elapsed = new();

    private CancellationTokenSource? runCts;
    private JobState state = JobState.Queued;
    private ContextState contextState;
    private TranslationWait waitReason;
    private SeriesContextRecord? contextRecord;
    private SeriesGlossary? glossary;
    private ChatUsage? contextUsage;
    private ChatErrorKind? configError;
    private int? configStatus;
    private int positionCue;
    private long? activeRevisionId;
    private ModelProfile? activeProfile;
    private string? activeFingerprint;
    private BatchLimits? activeLimits;
    private JobSnapshot cachedSnapshot;

    public TranslationJob(
        TranslationJobRequest request,
        IChatTransport transport,
        ITranslationStore store,
        Func<ILexicon?> lexiconProvider,
        ISettingsStore settingsStore,
        ISecretStore secrets,
        OutputEstimator outputEstimator,
        IDelay delay,
        IClock clock,
        IAppLog log,
        Func<double> random,
        Action<TranslationChanged> notify,
        SeriesContextPreparer? preparer,
        ISeriesContextStore? contexts,
        IRequestTraceStore? traces = null,
        INetworkStatus? network = null)
    {
        this.request = request;
        this.transport = transport;
        this.store = store;
        this.lexiconProvider = lexiconProvider;
        this.settingsStore = settingsStore;
        this.secrets = secrets;
        this.outputEstimator = outputEstimator;
        this.delay = delay;
        this.clock = clock;
        this.log = log;
        this.random = random;
        this.notify = notify;
        this.preparer = preparer;
        this.contexts = contexts;
        this.traces = traces;
        this.network = network;
        contextState = request.Series is null ? ContextState.NotNeeded : ContextState.NotGenerated;
        positionCue = request.StartCueIndex;
        cachedSnapshot = BuildSnapshotLocked();
    }

    public TranslationJobKey Key => request.Key;

    private void Notify(TranslationChangeKind kind, string? label, IReadOnlyList<int>? indices) =>
        notify(new TranslationChanged(request.MediaId, kind, label, indices) { TrackId = request.TrackId });

    public JobSnapshot Snapshot
    {
        get { lock (gate) return cachedSnapshot; }
    }

    public bool IsActive
    {
        get
        {
            lock (gate)
                return state is JobState.Queued or JobState.PreparingContext or JobState.Running;
        }
    }

    public void UpdatePosition(int cueIndex)
    {
        lock (gate)
            positionCue = cueIndex;
    }

    public void RequestStop()
    {
        CancellationTokenSource? cts;
        var markImmediately = false;
        lock (gate)
        {
            cts = runCts;
            if (state == JobState.Queued)
            {
                state = JobState.Stopped;
                waitReason = TranslationWait.None;
                foreach (var r in rows)
                {
                    if (r.State is BatchState.Waiting or BatchState.Requesting or BatchState.Retrying)
                        r.State = BatchState.Cancelled;
                }
                cachedSnapshot = BuildSnapshotLocked();
                markImmediately = true;
            }
        }

        try { cts?.Cancel(); } catch (ObjectDisposedException) { }

        if (markImmediately)
        {
            LogJobState();
            Notify(TranslationChangeKind.JobState, null, null);
        }
    }

    public bool PrepareRetry(string? singleLabel)
    {
        lock (gate)
        {
            if (IsActive || activeRevisionId is null)
                return false;

            var any = false;
            foreach (var r in rows)
            {
                if (r.Kind != TranslationRowKind.Batch || r.State != BatchState.Failed)
                    continue;
                if (singleLabel is not null && !string.Equals(r.Row.Label, singleLabel, StringComparison.Ordinal))
                    continue;

                r.State = BatchState.Waiting;
                r.Attempt = 0;
                r.Received = 0;
                r.Failures.Clear();
                r.TraceIds.Clear();
                r.Origin = singleLabel is not null ? BatchOrigin.UserRetry : BatchOrigin.RetryFailed;
                r.SplitFrom = null;
                any = true;
            }

            if (!any)
                return false;

            configError = null;
            configStatus = null;
            waitReason = TranslationWait.None;
            state = JobState.Queued;
            cachedSnapshot = BuildSnapshotLocked();
        }

        LogJobState();
        Notify(TranslationChangeKind.JobState, null, null);
        return true;
    }

    public async Task RunAsync(CancellationToken queueToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(queueToken);
        lock (gate)
        {
            if (state == JobState.Stopped)
                return;
            runCts = linked;
        }

        try
        {
            var isRetryRun = activeRevisionId is not null && rows.Count > 0;
            NetworkGate? networkGate = null;
            try
            {
                if (!isRetryRun)
                {
                    var init = await InitializeFirstRunAsync(linked.Token).ConfigureAwait(false);
                    if (!init.ShouldRun || init.Gate is null)
                        return;
                    networkGate = init.Gate;
                }
                else
                {
                    var baseUrl = activeProfile?.BaseUrl.AbsoluteUri ?? settingsStore.Current.Translation.BaseUrl;
                    networkGate = new NetworkGate(network, settingsStore, () => baseUrl);
                    SetState(JobState.Running);
                }

                await ExecuteWaitingBatchesAsync(networkGate, linked.Token).ConfigureAwait(false);
            }
            finally
            {
                networkGate?.Dispose();
            }
        }
        catch (OperationCanceledException)
        {
            MarkStopped();
        }
        catch (Exception ex)
        {
            log.Write("translation.worker", $"error={ex.GetType().Name}");
            MarkStopped();
        }
        finally
        {
            elapsed.Stop();
            lock (gate)
            {
                if (ReferenceEquals(runCts, linked))
                    runCts = null;
                cachedSnapshot = BuildSnapshotLocked();
            }
        }
    }

    private async Task<(bool ShouldRun, NetworkGate? Gate)> InitializeFirstRunAsync(CancellationToken ct)
    {
        var translationSettings = settingsStore.Current.Translation;
        var profile = ModelProfile.TryCreate(translationSettings);
        var key = secrets.Read(TranslationSecrets.ApiKey);
        if (profile is null || string.IsNullOrWhiteSpace(key))
        {
            lock (gate)
            {
                configError = ChatErrorKind.MissingKey;
                configStatus = null;
                state = JobState.ConfigurationError;
                cachedSnapshot = BuildSnapshotLocked();
            }
            LogJobState();
            Notify(TranslationChangeKind.JobState, null, null);
            return (false, null);
        }

        var fingerprint = CacheIdentity.Fingerprint(profile, LexiconSchema.Version);
        var reference = request.Reference;
        var cacheKey = CacheIdentity.CacheKey(request.SourceHash, fingerprint, reference?.Fingerprint ?? "");

        if (!request.Retranslate && store.Find(cacheKey, RevisionState.Ready) is { } ready)
        {
            lock (gate)
            {
                activeRevisionId = ready.Id;
                foreach (var cue in request.Cues)
                    doneCues.Add(cue.Index);
                LoadLockedContext(ready);
                state = JobState.Completed;
                cachedSnapshot = BuildSnapshotLocked();
            }
            LogJobState();
            Notify(TranslationChangeKind.JobState, null, null);
            return (false, null);
        }

        var networkGate = new NetworkGate(network, settingsStore, () => profile.BaseUrl.AbsoluteUri);
        var handOffGate = false;
        try
        {
            elapsed.Start();
            var revision = store.Find(cacheKey, RevisionState.Building);
            if (revision is not null)
            {
                lock (gate)
                    LoadLockedContext(revision);
            }
            else
            {
                GlossaryLock? glossaryLock = null;
                if (request.Series is { } series && preparer is not null)
                {
                    lock (gate)
                        contextState = ContextState.Generating;
                    SetState(JobState.PreparingContext);
                    while (true)
                    {
                        await WaitIfNeededAsync(networkGate, ct).ConfigureAwait(false);
                        using var segment = new SegmentCancellation(networkGate, ct);
                        try
                        {
                            var prepared = await preparer.PrepareWithUsageInternalAsync(
                                series, profile, request.AllowSearch, networkGate.IsLoopback ? null : network, segment.Token).ConfigureAwait(false);
                            if (prepared.Interrupted && !ct.IsCancellationRequested)
                                continue;
                            lock (gate)
                            {
                                contextUsage = prepared.Usage;
                                SetContext(prepared.Record);
                                if (contextRecord is { } record)
                                    glossaryLock = new(record.SeriesKey, record.Revision);
                            }
                            break;
                        }
                        catch (OperationCanceledException) when (!ct.IsCancellationRequested && segment.IsNetworkInterrupted)
                        {
                            // Retry preparation after network recovers.
                        }
                    }
                }
                ct.ThrowIfCancellationRequested();
                var revisionReference = reference is null ? null : new RevisionReference(reference.Fingerprint, reference.TrackLabel);
                revision = store.CreateBuilding(request.SourceHash, fingerprint, cacheKey, glossaryLock, request.Cues.Count, clock.UtcNow,
                    revisionReference);
            }

            var existing = store.LoadResults(revision.Id);
            var passthroughToSave = new List<CueResult>();
            foreach (var cue in request.Cues)
            {
                if (existing.ContainsKey(cue.Index))
                    continue;
                if (TranslationItems.IsPassthrough(cue.Text))
                    passthroughToSave.Add(new CueResult(cue.Index, cue.Text, []));
            }

            if (passthroughToSave.Count > 0)
                store.SaveResults(revision.Id, passthroughToSave);

            var allDone = new HashSet<int>(existing.Keys);
            foreach (var pt in passthroughToSave)
                allDone.Add(pt.CueIndex);

            var limits = new BatchLimits(
                translationSettings.FirstBatchSize,
                translationSettings.BatchSize,
                translationSettings.ContextCues,
                profile.ContextTokens,
                profile.MaxOutputTokens,
                ReasoningEfforts.ReserveTokens(profile.ReasoningEffort),
                outputEstimator.PerCue(fingerprint))
            {
                ReferencePerCue = reference is null ? 0 : TokenEstimator.ReferencePerCue(reference.CharsPerCue),
            };

            var fixedInputTokens = (TranslationPrompt.SystemFor(reference is not null).Length + 3) / 4 + 64;
            var planned = BatchPlanner.Plan(request.Cues, allDone, positionCue, limits, fixedInputTokens);
            var batchRows = planned.Where(r => r.Kind == TranslationRowKind.Batch).ToArray();
            var priorityFirstLabel = batchRows.Length > 0
                ? BatchPlanner.PriorityOrder(batchRows, positionCue).FirstOrDefault()?.Label
                : null;

            lock (gate)
            {
                activeRevisionId = revision.Id;
                activeProfile = profile;
                activeFingerprint = fingerprint;
                activeLimits = limits;
                doneCues.Clear();
                foreach (var id in allDone)
                    doneCues.Add(id);

                rows.Clear();
                foreach (var row in planned)
                {
                    var origin = row.Label == priorityFirstLabel
                        ? BatchOrigin.FirstFromPosition
                        : (row.FirstCue >= positionCue ? BatchOrigin.Forward : BatchOrigin.Backfill);
                    rows.Add(new MutableRow(row)
                    {
                        State = row.Kind == TranslationRowKind.Cached ? BatchState.Cached : BatchState.Waiting,
                        Origin = origin
                    });
                }
            }

            if (passthroughToSave.Count > 0)
            {
                RebuildSnapshot();
                Notify(TranslationChangeKind.Results, null, passthroughToSave.Select(p => p.CueIndex).ToArray());
            }

            if (!planned.Any(r => r.Kind == TranslationRowKind.Batch))
            {
                store.Promote(revision.Id);
                traces?.PruneAfterPromote(revision.Id);
                SetState(JobState.Completed);
                return (false, null);
            }

            SetState(JobState.Running);
            handOffGate = true;
            return (true, networkGate);
        }
        finally
        {
            if (!handOffGate)
                networkGate.Dispose();
        }
    }

    private void LoadLockedContext(TranslationRevision revision) =>
        SetContext(revision.Glossary is { } locked ? contexts?.Find(locked.SeriesKey, locked.Revision) : null);

    private void SetContext(SeriesContextRecord? record)
    {
        contextRecord = record is { IsReady: true } ? record : null;
        glossary = contextRecord is { } ready ? new(ready.Background, ready.Glossary) : null;
        contextState = contextRecord is not null ? ContextState.Ready : request.Series is null
            ? ContextState.NotNeeded : ContextState.FailedSkipped;
    }

    private async Task WaitIfNeededAsync(NetworkGate networkGate, CancellationToken ct)
    {
        while (networkGate.CurrentWait is var current && current != TranslationWait.None)
        {
            elapsed.Stop();
            var reasonName = current == TranslationWait.WiFi ? "wifi" : "network";
            lock (gate)
            {
                waitReason = current;
                cachedSnapshot = BuildSnapshotLocked();
            }
            log.Write("translation.wait", FormattableString.Invariant($"media={request.MediaId} reason={reasonName}"));
            Notify(TranslationChangeKind.JobState, null, null);

            await networkGate.WaitUntilReadyAsync(ct).ConfigureAwait(false);

            lock (gate)
            {
                waitReason = TranslationWait.None;
                cachedSnapshot = BuildSnapshotLocked();
            }
            log.Write("translation.wait", FormattableString.Invariant($"media={request.MediaId} reason=none"));
            Notify(TranslationChangeKind.JobState, null, null);
            elapsed.Start();
        }
    }

    private async Task ExecuteWaitingBatchesAsync(NetworkGate networkGate, CancellationToken ct)
    {
        var lexicon = lexiconProvider();
        var validator = new BatchResponseValidator(new GlossFilter(lexicon));
        var runner = new BatchRunner(transport, validator, outputEstimator, delay, random, log, traces, clock, network, networkGate.IsLoopback);
        var cueByIndex = request.Cues.ToDictionary(c => c.Index);

        while (true)
        {
            ct.ThrowIfCancellationRequested();
            await WaitIfNeededAsync(networkGate, ct).ConfigureAwait(false);

            using var segment = new SegmentCancellation(networkGate, ct);
            var inFlight = new List<Task>();
            var configErrorTriggered = false;
            var batchInterrupted = false;

            while (true)
            {
                if (!configErrorTriggered && !segment.IsNetworkInterrupted)
                    segment.Token.ThrowIfCancellationRequested();

                while (inFlight.Count < MaxConcurrentBatches && !configErrorTriggered && !segment.IsNetworkInterrupted && !segment.Token.IsCancellationRequested)
                {
                    var next = TakeNextWaitingRow();
                    if (next is null)
                        break;

                    var batchTask = RunSingleBatchAsync(next, runner, cueByIndex, lexicon, segment.Token,
                        () =>
                        {
                            configErrorTriggered = true;
                            segment.Cancel();
                        },
                        () => segment.IsNetworkInterrupted && !ct.IsCancellationRequested,
                        () => batchInterrupted = true);
                    inFlight.Add(batchTask);
                }

                if (inFlight.Count == 0)
                    break;

                var finished = await Task.WhenAny(inFlight).ConfigureAwait(false);
                inFlight.Remove(finished);
                try
                {
                    await finished.ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (configErrorTriggered || (segment.IsNetworkInterrupted && !ct.IsCancellationRequested))
                {
                    // Expected when config error or network wait cancels sibling in-flight batch.
                }
            }

            if (configErrorTriggered)
            {
                lock (gate)
                {
                    waitReason = TranslationWait.None;
                    foreach (var r in rows)
                    {
                        if (r.State is BatchState.Waiting or BatchState.Requesting or BatchState.Retrying)
                            r.State = BatchState.Cancelled;
                    }
                    state = JobState.ConfigurationError;
                    cachedSnapshot = BuildSnapshotLocked();
                }
                LogJobState();
                Notify(TranslationChangeKind.JobState, null, null);
                return;
            }

            if (ct.IsCancellationRequested)
            {
                MarkStopped();
                return;
            }

            if (segment.IsNetworkInterrupted || batchInterrupted)
                continue;

            var hasFailures = false;
            var allComplete = false;
            lock (gate)
            {
                hasFailures = rows.Any(r => r.State == BatchState.Failed);
                allComplete = !hasFailures && doneCues.Count >= request.Cues.Count;
            }

            if (allComplete && activeRevisionId.HasValue)
            {
                store.Promote(activeRevisionId.Value);
                traces?.PruneAfterPromote(activeRevisionId.Value);
                SetState(JobState.Completed);
            }
            else if (hasFailures)
            {
                SetState(JobState.CompletedWithFailures);
            }
            else
            {
                SetState(JobState.Completed);
            }
            return;
        }
    }

    private MutableRow? TakeNextWaitingRow()
    {
        lock (gate)
        {
            var waiting = rows.Where(r => r.State == BatchState.Waiting).ToList();
            if (waiting.Count == 0)
                return null;

            var ordered = BatchPlanner.PriorityOrder(waiting.Select(w => w.Row).ToArray(), positionCue);
            if (ordered.Count == 0)
                return null;

            var targetLabel = ordered[0].Label;
            var chosen = waiting.First(w => w.Row.Label == targetLabel);
            chosen.State = BatchState.Requesting;
            cachedSnapshot = BuildSnapshotLocked();
            return chosen;
        }
    }

    private async Task RunSingleBatchAsync(
        MutableRow target,
        BatchRunner runner,
        Dictionary<int, Cue> cueByIndex,
        ILexicon? lexicon,
        CancellationToken ct,
        Action onConfigError,
        Func<bool> isNetworkInterrupted,
        Action onInterrupted)
    {
        Notify(TranslationChangeKind.Batch, target.Row.Label, null);

        var missingIds = target.Row.CueIds.Where(id =>
        {
            lock (gate) return !doneCues.Contains(id);
        }).ToArray();

        if (missingIds.Length == 0)
        {
            lock (gate)
            {
                target.State = BatchState.Succeeded;
                cachedSnapshot = BuildSnapshotLocked();
            }
            Notify(TranslationChangeKind.Batch, target.Row.Label, null);
            return;
        }

        var items = missingIds.Select(id => TranslationItems.Create(cueByIndex[id], lexicon)).ToArray();
        var limits = activeLimits! with { OutputPerCue = outputEstimator.PerCue(activeFingerprint!) };
        BatchTraceContext? traceContext = null;
        if (activeRevisionId.HasValue)
        {
            BatchOrigin origin;
            string? splitFrom;
            lock (gate)
            {
                target.BatchKey = Guid.NewGuid().ToString("N");
                origin = target.Origin;
                splitFrom = target.SplitFrom;
            }
            traceContext = new BatchTraceContext(
                new TraceVideo(request.MediaId, request.Title, request.Season, request.Episode),
                activeRevisionId.Value,
                target.BatchKey,
                origin,
                splitFrom);
        }
        var work = new BatchWork(target.Row, request.Cues, items, glossary, activeProfile!, limits, activeFingerprint!)
        {
            Trace = traceContext,
            Reference = request.Reference,
            ReferenceSkip = request.ReferenceSkip,
        };
        var observer = new RowObserver(this, target);

        BatchOutcome outcome;
        try
        {
            outcome = await runner.RunAsync(work, observer, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            if (isNetworkInterrupted())
            {
                ResetRowToWaiting(target);
                return;
            }
            lock (gate)
            {
                if (target.State is BatchState.Requesting or BatchState.Retrying)
                    target.State = BatchState.Cancelled;
                cachedSnapshot = BuildSnapshotLocked();
            }
            Notify(TranslationChangeKind.Batch, target.Row.Label, null);
            throw;
        }

        switch (outcome)
        {
            case BatchOutcome.Interrupted:
                ResetRowToWaiting(target);
                onInterrupted();
                break;

            case BatchOutcome.Succeeded:
                lock (gate)
                {
                    target.State = BatchState.Succeeded;
                    cachedSnapshot = BuildSnapshotLocked();
                }
                Notify(TranslationChangeKind.Batch, target.Row.Label, null);
                break;

            case BatchOutcome.Split split:
                lock (gate)
                {
                    target.State = BatchState.Split;
                    var idx = rows.IndexOf(target);
                    var rowA = new MutableRow(split.A) { State = BatchState.Waiting, Origin = BatchOrigin.SplitFrom, SplitFrom = target.Row.Label };
                    var rowB = new MutableRow(split.B) { State = BatchState.Waiting, Origin = BatchOrigin.SplitFrom, SplitFrom = target.Row.Label };
                    if (idx >= 0)
                    {
                        rows.Insert(idx + 1, rowB);
                        rows.Insert(idx + 1, rowA);
                    }
                    else
                    {
                        rows.Add(rowA);
                        rows.Add(rowB);
                    }
                    cachedSnapshot = BuildSnapshotLocked();
                }
                Notify(TranslationChangeKind.Batch, target.Row.Label, null);
                break;

            case BatchOutcome.Failed failed:
                lock (gate)
                {
                    target.State = BatchState.Failed;
                    if (failed.IsConfigurationError)
                    {
                        var lastFailure = target.Failures.LastOrDefault();
                        configError = lastFailure?.Transport ?? ChatErrorKind.Unauthorized;
                        configStatus = lastFailure?.StatusCode;
                    }
                    cachedSnapshot = BuildSnapshotLocked();
                }
                Notify(TranslationChangeKind.Batch, target.Row.Label, null);
                if (failed.IsConfigurationError)
                    onConfigError();
                break;
        }
    }

    private void ResetRowToWaiting(MutableRow target)
    {
        lock (gate)
        {
            target.State = BatchState.Waiting;
            target.Attempt = 0;
            target.Received = 0;
            target.Failures.Clear();
            cachedSnapshot = BuildSnapshotLocked();
        }
        Notify(TranslationChangeKind.Batch, target.Row.Label, null);
    }

    private void MarkStopped()
    {
        lock (gate)
        {
            if (state == JobState.ConfigurationError)
                return;
            waitReason = TranslationWait.None;
            foreach (var r in rows)
            {
                if (r.State is BatchState.Waiting or BatchState.Requesting or BatchState.Retrying)
                    r.State = BatchState.Cancelled;
            }
            state = JobState.Stopped;
            if (contextState == ContextState.Generating)
                contextState = ContextState.NotGenerated;
            cachedSnapshot = BuildSnapshotLocked();
        }
        LogJobState();
        Notify(TranslationChangeKind.JobState, null, null);
    }

    private void SetState(JobState newState)
    {
        lock (gate)
        {
            state = newState;
            cachedSnapshot = BuildSnapshotLocked();
        }
        LogJobState();
        Notify(TranslationChangeKind.JobState, null, null);
    }

    private void RebuildSnapshot()
    {
        lock (gate)
            cachedSnapshot = BuildSnapshotLocked();
    }

    private void LogJobState()
    {
        var snap = Snapshot;
        log.Write(
            "translation.job",
            FormattableString.Invariant(
                $"media={request.MediaId} state={snap.State.ToString().ToLowerInvariant()} done={snap.DoneCues} total={snap.TotalCues}"));
    }

    private JobSnapshot BuildSnapshotLocked()
    {
        var rowSnaps = new List<BatchSnapshot>(rows.Count);
        var totalIn = contextUsage?.PromptTokens ?? 0;
        var totalOut = contextUsage?.CompletionTokens ?? 0;
        var totalReasoning = contextUsage?.ReasoningTokens;

        foreach (var r in rows)
        {
            var batchElapsed = TimeSpan.Zero;
            foreach (var u in r.Usages)
            {
                batchElapsed += u.Elapsed;
                if (u.Usage is { } usage)
                {
                    totalIn += usage.PromptTokens;
                    totalOut += usage.CompletionTokens;
                    if (usage.ReasoningTokens.HasValue)
                        totalReasoning = (totalReasoning ?? 0) + usage.ReasoningTokens.Value;
                }
            }

            rowSnaps.Add(new BatchSnapshot(
                r.Row.Label,
                r.Row.FirstCue,
                r.Row.LastCue,
                r.Kind,
                r.State,
                r.Attempt,
                r.Received,
                r.Row.CueIds.Count,
                r.Usages.ToArray(),
                batchElapsed,
                r.Failures.ToArray(),
                r.GlossCapHits)
            {
                TraceIds = r.TraceIds.ToArray()
            });
        }

        return new JobSnapshot(
            request.MediaId,
            request.Title,
            request.SourceHash,
            state,
            doneCues.Count,
            request.Cues.Count,
            rowSnaps,
            elapsed.Elapsed,
            totalIn,
            totalOut,
            totalReasoning,
            configError,
            configStatus,
            contextState)
        {
            TrackId = request.TrackId,
            TrackLabel = request.TrackLabel,
            ContextRecord = contextRecord,
            ContextUsage = contextUsage,
            RevisionId = activeRevisionId,
            Wait = waitReason
        };
    }

    private sealed class SegmentCancellation : IDisposable
    {
        private readonly NetworkGate networkGate;
        private readonly CancellationTokenSource cts;
        private int networkInterrupted;

        public SegmentCancellation(NetworkGate networkGate, CancellationToken parent)
        {
            this.networkGate = networkGate;
            cts = CancellationTokenSource.CreateLinkedTokenSource(parent);
            networkGate.Changed += OnNetworkChanged;
            if (networkGate.CurrentWait != TranslationWait.None)
                TripNetwork();
        }

        public CancellationToken Token => cts.Token;
        public bool IsNetworkInterrupted => Volatile.Read(ref networkInterrupted) != 0;

        public void Cancel()
        {
            try { cts.Cancel(); } catch (ObjectDisposedException) { }
        }

        public void Dispose()
        {
            networkGate.Changed -= OnNetworkChanged;
            cts.Dispose();
        }

        private void OnNetworkChanged(object? sender, EventArgs e)
        {
            if (networkGate.CurrentWait != TranslationWait.None)
                TripNetwork();
        }

        private void TripNetwork()
        {
            Interlocked.Exchange(ref networkInterrupted, 1);
            Cancel();
        }
    }

    private sealed class MutableRow(TranslationRow row)
    {
        public TranslationRow Row { get; } = row;
        public TranslationRowKind Kind => Row.Kind;
        public BatchState State { get; set; }
        public BatchOrigin Origin { get; set; }
        public string? SplitFrom { get; set; }
        public string? BatchKey { get; set; }
        public int Attempt { get; set; }
        public int Received { get; set; }
        public List<BatchAttemptUsage> Usages { get; } = [];
        public List<BatchAttemptFailure> Failures { get; } = [];
        public List<long> TraceIds { get; } = [];
        public int GlossCapHits { get; set; }
    }

    private sealed class RowObserver(TranslationJob job, MutableRow row) : IBatchObserver
    {
        public void Attempting(int attempt, bool isRetry)
        {
            lock (job.gate)
            {
                row.Attempt = attempt;
                row.State = isRetry ? BatchState.Retrying : BatchState.Requesting;
                job.cachedSnapshot = job.BuildSnapshotLocked();
            }
            job.Notify(TranslationChangeKind.Batch, row.Row.Label, null);
        }

        public void Received(int itemCount)
        {
            lock (job.gate)
            {
                row.Received = itemCount;
                job.cachedSnapshot = job.BuildSnapshotLocked();
            }
            job.Notify(TranslationChangeKind.Batch, row.Row.Label, null);
        }

        public void Accepted(IReadOnlyList<CueResult> results)
        {
            if (results.Count == 0 || !job.activeRevisionId.HasValue)
                return;

            job.store.SaveResults(job.activeRevisionId.Value, results);
            var ids = new int[results.Count];
            lock (job.gate)
            {
                for (var i = 0; i < results.Count; i++)
                {
                    ids[i] = results[i].CueIndex;
                    job.doneCues.Add(results[i].CueIndex);
                }
                job.cachedSnapshot = job.BuildSnapshotLocked();
            }
            job.Notify(TranslationChangeKind.Results, row.Row.Label, ids);
        }

        public void Usage(BatchAttemptUsage usage)
        {
            lock (job.gate)
            {
                row.Usages.Add(usage);
                job.cachedSnapshot = job.BuildSnapshotLocked();
            }
            job.Notify(TranslationChangeKind.Batch, row.Row.Label, null);
        }

        public void AttemptFailed(BatchAttemptFailure failure)
        {
            lock (job.gate)
            {
                row.Failures.Add(failure);
                job.cachedSnapshot = job.BuildSnapshotLocked();
            }
            job.Notify(TranslationChangeKind.Batch, row.Row.Label, null);
        }

        public void TraceSaved(long traceId)
        {
            lock (job.gate)
            {
                row.TraceIds.Add(traceId);
                job.cachedSnapshot = job.BuildSnapshotLocked();
            }
            job.Notify(TranslationChangeKind.Batch, row.Row.Label, null);
        }
    }
}
