using System.Diagnostics;
using System.Globalization;
using System.Text;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Batching;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Requests;
using CineGloss.Core.Translation.Reference;
using CineGloss.Core.Translation.Tracing;
using CineGloss.Core.Translation.Validation;

namespace CineGloss.Core.Translation.Running;

public sealed class BatchRunner(
    IChatTransport transport,
    BatchResponseValidator validator,
    OutputEstimator estimator,
    IDelay delay,
    Func<double> random,
    IAppLog log,
    IRequestTraceStore? traces = null,
    IClock? clock = null,
    INetworkStatus? network = null,
    bool ignoreNetwork = false)
{
    public const int MaxRetries = 3;
    private static readonly TimeSpan MaxRetryAfter = TimeSpan.FromSeconds(60);

    public async Task<BatchOutcome> RunAsync(BatchWork work, IBatchObserver observer, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(work);
        ArgumentNullException.ThrowIfNull(observer);

        var cuePosByIndex = new Dictionary<int, int>(work.Cues.Count);
        for (var i = 0; i < work.Cues.Count; i++)
            cuePosByIndex[work.Cues[i].Index] = i;

        var pending = work.Items.ToList();
        var isRepair = false;
        var attempt = 1;
        var wholeRetryCount = 0;
        var shouldTrace = traces is not null && clock is not null && work.Trace is not null;

        while (true)
        {
            ct.ThrowIfCancellationRequested();
            observer.Attempting(attempt, attempt > 1);

            var (before, after) = BuildContext(work.Cues, cuePosByIndex, pending, work.Limits.ContextCues, isRepair);
            var window = work.Reference is { } reference
                ? ReferenceWindow.Select(reference, pending.Select(item => work.Cues[cuePosByIndex[item.Id]]).ToArray())
                : ReferenceWindow.Empty;
            var system = TranslationPrompt.SystemFor(!window.IsEmpty);
            var userMessage = TranslationRequestBuilder.BuildUserWithParts(work.Glossary, before, pending, after, window);
            var userJson = userMessage.Json;
            var estIn = EstimateInputTokens(system, userJson);
            var estOut = (int)Math.Ceiling(1.5 * pending.Count * work.Limits.OutputPerCue);
            var maxTokens = TokenEstimator.MaxTokens(pending.Count, work.Limits);
            var recorder = shouldTrace ? new TraceRecorder(clock!.UtcNow) : null;
            var requestNetworkSeq = network?.Current.Sequence ?? 0;
            var request = new ChatRequest(work.Profile, system, userJson, maxTokens, JsonObject: true)
            {
                Trace = recorder
            };

            var serviceTag = work.Profile.Provider == ChatProvider.DeepSeek ? "deepseek" : "openai-compatible";
            log.Write(
                "translation.request",
                FormattableString.Invariant(
                    $"batch={work.Row.Label} attempt={attempt} kind={(isRepair ? "repair" : "full")} cues={pending.Count} est_in={estIn} est_out={estOut} max_tokens={maxTokens} service={serviceTag}"));

            var sw = Stopwatch.StartNew();
            var contentBuilder = new StringBuilder();
            var idMarkerCount = 0;
            ChatStreamUpdate.Completed? completed = null;

            void RecordAttempt(
                TraceOutcome outcome,
                BatchFailureKind? failureKind = null,
                ChatErrorKind? transportError = null,
                BatchValidation? validationResult = null)
            {
                if (recorder is null)
                    return;
                SaveTrace(
                    work,
                    observer,
                    recorder,
                    attempt,
                    isRepair,
                    pending,
                    cuePosByIndex,
                    userMessage,
                    window,
                    system.Length,
                    estIn,
                    estOut,
                    maxTokens,
                    contentBuilder.ToString(),
                    completed,
                    new TraceResult(
                        outcome,
                        failureKind,
                        transportError,
                        validationResult is null ? null : validationResult.Parsed,
                        validationResult is { Parsed: true } ? validationResult.ItemCount : null,
                        validationResult?.ExtraIds ?? 0,
                        validationResult is { Parsed: true } ? validationResult.Reports : []));
            }

            try
            {
                await foreach (var update in transport.StreamAsync(request, ct).ConfigureAwait(false))
                {
                    if (update is ChatStreamUpdate.Content chunk)
                    {
                        var prevLen = contentBuilder.Length;
                        contentBuilder.Append(chunk.Text);
                        var added = IdMarkers.CountNew(contentBuilder, prevLen);
                        if (added > 0)
                        {
                            idMarkerCount += added;
                            observer.Received(idMarkerCount);
                        }
                    }
                    else if (update is ChatStreamUpdate.Completed done)
                    {
                        completed = done;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                RecordAttempt(TraceOutcome.Cancelled);
                throw;
            }
            catch (ChatTransportException ex)
            {
                sw.Stop();
                if (!ignoreNetwork && network is not null &&
                    ex.Kind is ChatErrorKind.Network or ChatErrorKind.Timeout &&
                    network.Current.Sequence != requestNetworkSeq)
                {
                    RecordAttempt(TraceOutcome.Cancelled);
                    return new BatchOutcome.Interrupted();
                }

                observer.Usage(new BatchAttemptUsage(attempt, isRepair, estIn, estOut, null, sw.Elapsed));

                if (ex.IsConfigurationError)
                {
                    ReportFailure(
                        observer,
                        work.Row.Label,
                        new BatchAttemptFailure(attempt, BatchFailureKind.Transport, ex.Kind, ex.StatusCode, [], pending.Count, 0, null, null));
                    RecordAttempt(TraceOutcome.Failed, BatchFailureKind.Transport, ex.Kind);
                    return new BatchOutcome.Failed(IsConfigurationError: true);
                }

                if (ex.RetryAfter is { } ra && ra > MaxRetryAfter)
                {
                    var waitSec = (int)Math.Ceiling(ra.TotalSeconds);
                    ReportFailure(
                        observer,
                        work.Row.Label,
                        new BatchAttemptFailure(attempt, BatchFailureKind.RetryAfterTooLong, ex.Kind, ex.StatusCode, [], pending.Count, 0, null, waitSec));
                    RecordAttempt(TraceOutcome.Failed, BatchFailureKind.RetryAfterTooLong, ex.Kind);
                    return new BatchOutcome.Failed(IsConfigurationError: false);
                }

                ReportFailure(
                    observer,
                    work.Row.Label,
                    new BatchAttemptFailure(attempt, BatchFailureKind.Transport, ex.Kind, ex.StatusCode, [], pending.Count, 0, null, null));

                if (!ex.IsRetryable || attempt - 1 >= MaxRetries)
                {
                    RecordAttempt(TraceOutcome.Failed, BatchFailureKind.Transport, ex.Kind);
                    return new BatchOutcome.Failed(IsConfigurationError: false);
                }

                RecordAttempt(TraceOutcome.RetryNext, BatchFailureKind.Transport, ex.Kind);
                wholeRetryCount++;
                var wait = ex.RetryAfter ?? BackoffDelay(wholeRetryCount);
                await delay.DelayAsync(wait, ct).ConfigureAwait(false);
                attempt++;
                continue;
            }

            sw.Stop();
            var usage = completed?.Usage;
            observer.Usage(new BatchAttemptUsage(attempt, isRepair, estIn, estOut, usage, sw.Elapsed));

            log.Write(
                "translation.response",
                FormattableString.Invariant(
                    $"batch={work.Row.Label} attempt={attempt} status=200 finish={completed?.RawFinishReason ?? "unknown"} ms={(long)sw.Elapsed.TotalMilliseconds} in={FormatOptInt(usage?.PromptTokens)} out={FormatOptInt(usage?.CompletionTokens)} reasoning={FormatOptInt(usage?.ReasoningTokens)} cache_hit={FormatOptInt(usage?.CacheHitTokens)}"));

            var finish = completed?.Finish ?? ChatFinish.Unknown;
            if (finish == ChatFinish.Length)
            {
                if (pending.Count <= 1)
                {
                    ReportFailure(
                        observer,
                        work.Row.Label,
                        new BatchAttemptFailure(attempt, BatchFailureKind.TruncatedSingle, null, 200, [], pending.Count, 0, completed?.RawFinishReason, null));
                    RecordAttempt(TraceOutcome.Failed, BatchFailureKind.TruncatedSingle);
                    return new BatchOutcome.Failed(IsConfigurationError: false);
                }

                ReportFailure(
                    observer,
                    work.Row.Label,
                    new BatchAttemptFailure(attempt, BatchFailureKind.Truncated, null, 200, [], pending.Count, 0, completed?.RawFinishReason, null));
                RecordAttempt(TraceOutcome.Split, BatchFailureKind.Truncated);

                var rowToSplit = isRepair
                    ? new TranslationRow(work.Row.Label, pending[0].Id, pending[^1].Id, TranslationRowKind.Batch, pending.Select(i => i.Id).ToArray())
                    : work.Row;
                var (a, b) = BatchPlanner.Split(rowToSplit);
                return new BatchOutcome.Split(a, b);
            }

            if (finish == ChatFinish.ContentFilter)
            {
                ReportFailure(observer, work.Row.Label, new BatchAttemptFailure(attempt, BatchFailureKind.ContentFilter, null, 200, [], pending.Count, 0, completed?.RawFinishReason, null));
                RecordAttempt(TraceOutcome.Failed, BatchFailureKind.ContentFilter);
                return new BatchOutcome.Failed(IsConfigurationError: false);
            }

            if (finish == ChatFinish.ToolCalls)
            {
                ReportFailure(observer, work.Row.Label, new BatchAttemptFailure(attempt, BatchFailureKind.ToolCalls, null, 200, [], pending.Count, 0, completed?.RawFinishReason, null));
                RecordAttempt(TraceOutcome.Failed, BatchFailureKind.ToolCalls);
                return new BatchOutcome.Failed(IsConfigurationError: false);
            }

            if (finish is ChatFinish.InsufficientResource or ChatFinish.Aborted)
            {
                ReportFailure(observer, work.Row.Label, new BatchAttemptFailure(attempt, BatchFailureKind.Transport, ChatErrorKind.ServerError, 200, [], pending.Count, 0, completed?.RawFinishReason, null));
                if (attempt - 1 >= MaxRetries)
                {
                    RecordAttempt(TraceOutcome.Failed, BatchFailureKind.Transport, ChatErrorKind.ServerError);
                    return new BatchOutcome.Failed(IsConfigurationError: false);
                }
                RecordAttempt(TraceOutcome.RetryNext, BatchFailureKind.Transport, ChatErrorKind.ServerError);
                wholeRetryCount++;
                await delay.DelayAsync(BackoffDelay(wholeRetryCount), ct).ConfigureAwait(false);
                attempt++;
                continue;
            }

            if (finish != ChatFinish.Stop)
            {
                ReportFailure(observer, work.Row.Label, new BatchAttemptFailure(attempt, BatchFailureKind.UnknownFinish, null, 200, [], pending.Count, 0, completed?.RawFinishReason, null));
                RecordAttempt(TraceOutcome.Failed, BatchFailureKind.UnknownFinish);
                return new BatchOutcome.Failed(IsConfigurationError: false);
            }

            var content = contentBuilder.ToString();
            if (string.IsNullOrWhiteSpace(content))
            {
                ReportFailure(observer, work.Row.Label, new BatchAttemptFailure(attempt, BatchFailureKind.Empty, null, 200, [], pending.Count, 0, completed?.RawFinishReason, null));
                if (attempt - 1 >= MaxRetries)
                {
                    RecordAttempt(TraceOutcome.Failed, BatchFailureKind.Empty);
                    return new BatchOutcome.Failed(IsConfigurationError: false);
                }
                RecordAttempt(TraceOutcome.RetryNext, BatchFailureKind.Empty);
                wholeRetryCount++;
                await delay.DelayAsync(BackoffDelay(wholeRetryCount), ct).ConfigureAwait(false);
                attempt++;
                continue;
            }

            var validation = validator.Validate(content, pending, readSource: !window.IsEmpty);
            if (!validation.Parsed)
            {
                ReportFailure(observer, work.Row.Label, new BatchAttemptFailure(attempt, BatchFailureKind.Unparsable, null, 200, [], pending.Count, 0, completed?.RawFinishReason, null));
                if (attempt - 1 >= MaxRetries)
                {
                    RecordAttempt(TraceOutcome.Failed, BatchFailureKind.Unparsable, validationResult: validation);
                    return new BatchOutcome.Failed(IsConfigurationError: false);
                }
                RecordAttempt(TraceOutcome.RetryNext, BatchFailureKind.Unparsable, validationResult: validation);
                wholeRetryCount++;
                await delay.DelayAsync(BackoffDelay(wholeRetryCount), ct).ConfigureAwait(false);
                attempt++;
                continue;
            }

            if (usage is not null && validation.Accepted.Count > 0)
                estimator.Record(work.ProfileFingerprint, pending.Count, usage);

            if (validation.Accepted.Count > 0)
                observer.Accepted(validation.Accepted);

            if (validation.Failed.Count == 0)
            {
                RecordAttempt(TraceOutcome.Succeeded, validationResult: validation);
                return new BatchOutcome.Succeeded();
            }

            ReportFailure(
                observer,
                work.Row.Label,
                new BatchAttemptFailure(attempt, BatchFailureKind.Validation, null, 200, validation.Failed, pending.Count, validation.Accepted.Count, completed?.RawFinishReason, null));

            if (attempt - 1 >= MaxRetries)
            {
                RecordAttempt(TraceOutcome.Failed, BatchFailureKind.Validation, validationResult: validation);
                return new BatchOutcome.Failed(IsConfigurationError: false);
            }

            RecordAttempt(TraceOutcome.RepairNext, BatchFailureKind.Validation, validationResult: validation);
            var failedIds = validation.Failed.Select(f => f.CueIndex).ToHashSet();
            pending = pending.Where(i => failedIds.Contains(i.Id)).ToList();
            isRepair = true;
            attempt++;
        }
    }

    private void SaveTrace(
        BatchWork work,
        IBatchObserver observer,
        TraceRecorder recorder,
        int attempt,
        bool isRepair,
        List<TranslationItem> pending,
        Dictionary<int, int> cuePosByIndex,
        UserMessage userMessage,
        ReferenceWindow window,
        int systemChars,
        int estIn,
        int estOut,
        int maxTokens,
        string content,
        ChatStreamUpdate.Completed? completed,
        TraceResult result)
    {
        try
        {
            var ctx = work.Trace!;
            var pendingSet = pending.Select(p => p.Id).ToHashSet();
            var notSent = new List<TraceNotSent>();
            foreach (var cueId in work.Row.CueIds)
            {
                if (pendingSet.Contains(cueId))
                    continue;
                var text = cuePosByIndex.TryGetValue(cueId, out var pos) ? work.Cues[pos].Text : string.Empty;
                var reason = TranslationItems.IsPassthrough(text)
                    ? NotSentReason.NoLetters
                    : NotSentReason.AlreadyAccepted;
                notSent.Add(new TraceNotSent(cueId, text, reason));
            }

            var rawMax = 1.5 * Math.Max(1, pending.Count) * work.Limits.OutputPerCue + 256 + work.Limits.ThinkingReserve;
            var uncapped = 128 * (int)Math.Ceiling(rawMax / 128.0);
            TraceReference? tracedReference = null;
            if (!window.IsEmpty && work.Reference is { } reference)
            {
                tracedReference = new TraceReference(reference.TrackLabel, (long)Math.Round(reference.Offset.TotalMilliseconds),
                    reference.Fingerprint, window.Cues.Select(cue => new TraceReferenceLine(cue.Rid, cue.Text)).ToArray());
                result = result with
                {
                    Cues = result.Cues.Select(cue => window.RefsByCue.TryGetValue(cue.CueIndex, out var refs)
                        ? cue with { Refs = refs }
                        : cue).ToArray(),
                };
            }

            var record = new TraceRecord
            {
                FormatVersion = 1,
                Kind = TraceKind.Batch,
                Video = ctx.Video,
                RevisionId = ctx.RevisionId,
                BatchKey = ctx.BatchKey,
                BatchLabel = work.Row.Label,
                FirstCue = work.Row.FirstCue,
                LastCue = work.Row.LastCue,
                Origin = ctx.Origin,
                SplitFrom = ctx.SplitFrom,
                Attempt = attempt,
                IsRepair = isRepair,
                SentUtc = recorder.SentUtc,
                Config = new TraceConfig(
                    work.Profile.Provider,
                    work.Profile.BaseUrl.Host,
                    work.Profile.Model,
                    string.IsNullOrEmpty(work.Profile.ReasoningEffort) ? null : work.Profile.ReasoningEffort,
                    TranslationPrompt.PromptVersion,
                    TranslationPrompt.OutputFormatVersion,
                    TranslationPrompt.GlossRuleVersion)
                {
                    ReferencePromptVersion = tracedReference is null ? null : TranslationPrompt.ReferencePromptVersion,
                },
                Estimate = new TraceEstimate(
                    estIn,
                    estOut,
                    maxTokens,
                    pending.Count,
                    work.Limits.OutputPerCue,
                    work.Limits.OutputPerCue == TokenEstimator.InitialOutputPerCue,
                    work.Limits.ThinkingReserve,
                    work.Limits.MaxOutputTokens,
                    uncapped > work.Limits.MaxOutputTokens),
                Composition = new TraceComposition(
                    systemChars,
                    userMessage.Json.Length,
                    userMessage.Parts,
                    notSent),
                Request = recorder.Request,
                Response = recorder.BuildResponse(content, completed),
                Result = result,
                Series = null,
                Reference = tracedReference,
                ReferenceSkipped = tracedReference is not null ? null
                    : work.Reference is not null ? ReferenceSkipReason.EmptyWindow : work.ReferenceSkip,
            };

            traces!.Save(record, id => observer.TraceSaved(id));
        }
        catch (Exception ex)
        {
            log.Write("translation.trace", $"status=error kind={ex.GetType().Name}");
        }
    }

    private void ReportFailure(IBatchObserver observer, string batchLabel, BatchAttemptFailure failure)
    {
        observer.AttemptFailed(failure);
        var missing = failure.Cues.Count(c => c.Reason == CueFailureReason.Missing);
        var invalid = failure.Cues.Count - missing;
        log.Write(
            "translation.failure",
            FormattableString.Invariant(
                $"batch={batchLabel} attempt={failure.Attempt} kind={failure.Kind} missing={missing} invalid={invalid}"));
    }

    private TimeSpan BackoffDelay(int retryIndex)
    {
        var baseSeconds = retryIndex switch
        {
            1 => 2.0,
            2 => 4.0,
            _ => 8.0
        };
        var jitter = 0.8 + 0.4 * Math.Clamp(random(), 0.0, 1.0);
        return TimeSpan.FromSeconds(baseSeconds * jitter);
    }

    private static (IReadOnlyList<Cue> Before, IReadOnlyList<Cue> After) BuildContext(
        IReadOnlyList<Cue> cues,
        Dictionary<int, int> cuePosByIndex,
        List<TranslationItem> pending,
        int contextCues,
        bool isRepair)
    {
        if (pending.Count == 0 || contextCues <= 0)
            return ([], []);

        var firstPos = cuePosByIndex[pending[0].Id];
        var lastPos = cuePosByIndex[pending[^1].Id];

        var beforeStart = Math.Max(0, firstPos - contextCues);
        var before = new List<Cue>();
        if (!isRepair)
        {
            for (var i = beforeStart; i < firstPos; i++)
                before.Add(cues[i]);
        }
        else
        {
            var pendingIds = pending.Select(p => p.Id).ToHashSet();
            for (var i = beforeStart; i <= lastPos; i++)
            {
                if (!pendingIds.Contains(cues[i].Index))
                    before.Add(cues[i]);
            }
        }

        var afterEnd = Math.Min(cues.Count - 1, lastPos + contextCues);
        var after = new List<Cue>();
        for (var i = lastPos + 1; i <= afterEnd; i++)
            after.Add(cues[i]);

        return (before, after);
    }

    private static int EstimateInputTokens(string systemPrompt, string userJson) =>
        (systemPrompt.Length + userJson.Length + 3) / 4 + 64;

    private static string FormatOptInt(int? value) =>
        value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) : "na";
}
