using System.Diagnostics;
using System.Globalization;
using System.Text;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Batching;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Requests;
using CineGloss.Core.Translation.Validation;

namespace CineGloss.Core.Translation.Running;

public sealed class BatchRunner(
    IChatTransport transport,
    BatchResponseValidator validator,
    OutputEstimator estimator,
    IDelay delay,
    Func<double> random,
    IAppLog log)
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
        var previewSent = 0;

        while (true)
        {
            ct.ThrowIfCancellationRequested();
            observer.Attempting(attempt, attempt > 1);

            var (before, after) = BuildContext(work.Cues, cuePosByIndex, pending, work.Limits.ContextCues, isRepair);
            var userJson = TranslationRequestBuilder.BuildUser(work.Glossary, before, pending, after);
            var estIn = EstimateInputTokens(TranslationPrompt.System, userJson);
            var estOut = (int)Math.Ceiling(1.5 * pending.Count * work.Limits.OutputPerCue);
            var maxTokens = TokenEstimator.MaxTokens(pending.Count, work.Limits);
            var request = new ChatRequest(work.Profile, TranslationPrompt.System, userJson, maxTokens, JsonObject: true);

            var serviceTag = work.Profile.Provider == ChatProvider.DeepSeek ? "deepseek" : "openai-compatible";
            log.Write(
                "translation.request",
                FormattableString.Invariant(
                    $"batch={work.Row.Label} attempt={attempt} kind={(isRepair ? "repair" : "full")} cues={pending.Count} est_in={estIn} est_out={estOut} max_tokens={maxTokens} service={serviceTag}"));

            var sw = Stopwatch.StartNew();
            var contentBuilder = new StringBuilder();
            var idMarkerCount = 0;
            ChatStreamUpdate.Completed? completed = null;

            try
            {
                await foreach (var update in transport.StreamAsync(request, ct).ConfigureAwait(false))
                {
                    if (update is ChatStreamUpdate.Content chunk)
                    {
                        var prevLen = contentBuilder.Length;
                        contentBuilder.Append(chunk.Text);
                        var added = CountNewIdMarkers(contentBuilder, prevLen);
                        if (added > 0)
                        {
                            idMarkerCount += added;
                            observer.Received(idMarkerCount, null);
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
                throw;
            }
            catch (ChatTransportException ex)
            {
                sw.Stop();
                observer.Usage(new BatchAttemptUsage(attempt, isRepair, estIn, estOut, null, sw.Elapsed));

                if (ex.IsConfigurationError)
                {
                    ReportFailure(
                        observer,
                        work.Row.Label,
                        new BatchAttemptFailure(attempt, BatchFailureKind.Transport, ex.Kind, ex.StatusCode, [], pending.Count, 0, null, null));
                    return new BatchOutcome.Failed(IsConfigurationError: true);
                }

                if (ex.RetryAfter is { } ra && ra > MaxRetryAfter)
                {
                    var waitSec = (int)Math.Ceiling(ra.TotalSeconds);
                    ReportFailure(
                        observer,
                        work.Row.Label,
                        new BatchAttemptFailure(attempt, BatchFailureKind.RetryAfterTooLong, ex.Kind, ex.StatusCode, [], pending.Count, 0, null, waitSec));
                    return new BatchOutcome.Failed(IsConfigurationError: false);
                }

                ReportFailure(
                    observer,
                    work.Row.Label,
                    new BatchAttemptFailure(attempt, BatchFailureKind.Transport, ex.Kind, ex.StatusCode, [], pending.Count, 0, null, null));

                if (!ex.IsRetryable || attempt - 1 >= MaxRetries)
                    return new BatchOutcome.Failed(IsConfigurationError: false);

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
                    return new BatchOutcome.Failed(IsConfigurationError: false);
                }

                ReportFailure(
                    observer,
                    work.Row.Label,
                    new BatchAttemptFailure(attempt, BatchFailureKind.Truncated, null, 200, [], pending.Count, 0, completed?.RawFinishReason, null));

                var rowToSplit = isRepair
                    ? new TranslationRow(work.Row.Label, pending[0].Id, pending[^1].Id, TranslationRowKind.Batch, pending.Select(i => i.Id).ToArray())
                    : work.Row;
                var (a, b) = BatchPlanner.Split(rowToSplit);
                return new BatchOutcome.Split(a, b);
            }

            if (finish == ChatFinish.ContentFilter)
            {
                ReportFailure(observer, work.Row.Label, new BatchAttemptFailure(attempt, BatchFailureKind.ContentFilter, null, 200, [], pending.Count, 0, completed?.RawFinishReason, null));
                return new BatchOutcome.Failed(IsConfigurationError: false);
            }

            if (finish == ChatFinish.ToolCalls)
            {
                ReportFailure(observer, work.Row.Label, new BatchAttemptFailure(attempt, BatchFailureKind.ToolCalls, null, 200, [], pending.Count, 0, completed?.RawFinishReason, null));
                return new BatchOutcome.Failed(IsConfigurationError: false);
            }

            if (finish is ChatFinish.InsufficientResource or ChatFinish.Aborted)
            {
                ReportFailure(observer, work.Row.Label, new BatchAttemptFailure(attempt, BatchFailureKind.Transport, ChatErrorKind.ServerError, 200, [], pending.Count, 0, completed?.RawFinishReason, null));
                if (attempt - 1 >= MaxRetries)
                    return new BatchOutcome.Failed(IsConfigurationError: false);
                wholeRetryCount++;
                await delay.DelayAsync(BackoffDelay(wholeRetryCount), ct).ConfigureAwait(false);
                attempt++;
                continue;
            }

            if (finish != ChatFinish.Stop)
            {
                ReportFailure(observer, work.Row.Label, new BatchAttemptFailure(attempt, BatchFailureKind.UnknownFinish, null, 200, [], pending.Count, 0, completed?.RawFinishReason, null));
                return new BatchOutcome.Failed(IsConfigurationError: false);
            }

            var content = contentBuilder.ToString();
            if (string.IsNullOrWhiteSpace(content))
            {
                ReportFailure(observer, work.Row.Label, new BatchAttemptFailure(attempt, BatchFailureKind.Empty, null, 200, [], pending.Count, 0, completed?.RawFinishReason, null));
                if (attempt - 1 >= MaxRetries)
                    return new BatchOutcome.Failed(IsConfigurationError: false);
                wholeRetryCount++;
                await delay.DelayAsync(BackoffDelay(wholeRetryCount), ct).ConfigureAwait(false);
                attempt++;
                continue;
            }

            var validation = validator.Validate(content, pending);
            if (!validation.Parsed)
            {
                ReportFailure(observer, work.Row.Label, new BatchAttemptFailure(attempt, BatchFailureKind.Unparsable, null, 200, [], pending.Count, 0, completed?.RawFinishReason, null));
                if (attempt - 1 >= MaxRetries)
                    return new BatchOutcome.Failed(IsConfigurationError: false);
                wholeRetryCount++;
                await delay.DelayAsync(BackoffDelay(wholeRetryCount), ct).ConfigureAwait(false);
                attempt++;
                continue;
            }

            if (usage is not null && validation.Accepted.Count > 0)
                estimator.Record(work.ProfileFingerprint, pending.Count, usage);

            if (validation.Accepted.Count > 0)
            {
                observer.Accepted(validation.Accepted);
                foreach (var res in validation.Accepted)
                {
                    if (previewSent >= 3)
                        break;
                    var firstLine = res.Translation.ReplaceLineEndings("\n").Split('\n')[0];
                    observer.Received(idMarkerCount, $"{res.CueIndex + 1}｜{firstLine}");
                    previewSent++;
                }
            }

            if (validation.Failed.Count == 0)
                return new BatchOutcome.Succeeded();

            ReportFailure(
                observer,
                work.Row.Label,
                new BatchAttemptFailure(attempt, BatchFailureKind.Validation, null, 200, validation.Failed, pending.Count, validation.Accepted.Count, completed?.RawFinishReason, null));

            if (attempt - 1 >= MaxRetries)
                return new BatchOutcome.Failed(IsConfigurationError: false);

            var failedIds = validation.Failed.Select(f => f.CueIndex).ToHashSet();
            pending = pending.Where(i => failedIds.Contains(i.Id)).ToList();
            isRepair = true;
            attempt++;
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

    private static int CountNewIdMarkers(StringBuilder sb, int prevLen)
    {
        const string marker = "\"id\":";
        var start = Math.Max(0, prevLen - marker.Length + 1);
        var count = 0;
        var limit = sb.Length - marker.Length;
        for (var i = start; i <= limit; i++)
        {
            var matched = true;
            for (var j = 0; j < marker.Length; j++)
            {
                if (sb[i + j] != marker[j])
                {
                    matched = false;
                    break;
                }
            }
            if (matched)
            {
                count++;
                i += marker.Length - 1;
            }
        }
        return count;
    }

    private static string FormatOptInt(int? value) =>
        value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) : "na";
}
