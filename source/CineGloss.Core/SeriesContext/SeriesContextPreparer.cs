using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Core.Translation.Requests;
using CineGloss.Core.Translation.Running;
using CineGloss.Core.Translation.Tracing;

namespace CineGloss.Core.SeriesContext;

public sealed class SeriesContextPreparer(
    IChatTransport transport,
    ISearchProvider search,
    ISeriesContextStore store,
    ISettingsStore settings,
    IDelay delay,
    IClock clock,
    IAppLog log,
    IRequestTraceStore? traces = null)
{
    public static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(60);

    public async Task<SeriesContextRecord?> PrepareAsync(SeriesRequest request, ModelProfile profile, bool allowSearch, CancellationToken ct) =>
        (await PrepareWithUsageAsync(request, profile, allowSearch, ct).ConfigureAwait(false)).Record;

    internal async Task<(SeriesContextRecord? Record, ChatUsage? Usage)> PrepareWithUsageAsync(
        SeriesRequest request, ModelProfile profile, bool allowSearch, CancellationToken ct)
    {
        var result = await PrepareWithUsageInternalAsync(request, profile, allowSearch, network: null, ct).ConfigureAwait(false);
        return (result.Record, result.Usage);
    }

    internal async Task<(SeriesContextRecord? Record, ChatUsage? Usage, bool Interrupted)> PrepareWithUsageInternalAsync(
        SeriesRequest request, ModelProfile profile, bool allowSearch, INetworkStatus? network, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var start = clock.UtcNow;
        if (SeriesRequests.LatestReady(store, request) is { } existing)
        {
            LogContext(request.SeriesKey, "reused", start, 0, existing.Glossary.Count);
            return (existing, null, false);
        }

        var startNetworkSeq = network?.Current.Sequence ?? 0;
        using var workCancellation = CancellationTokenSource.CreateLinkedTokenSource(ct);
        using var timerCancellation = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var useSearch = allowSearch && settings.Current.Translation.WebSearch && profile.Provider == ChatProvider.DeepSeek;
        var progress = new PreparationProgress(start);
        var timer = delay.DelayAsync(TimeLimit, timerCancellation.Token);
        var work = PrepareContentAsync(request, profile, useSearch, progress, workCancellation.Token);
        ContextContent? content = null;
        SeriesContextRecord? savedRecord = null;
        var timedOut = false;
        var cancelled = false;
        ChatErrorKind? transportError = null;
        string? parseError = null;

        try
        {
            try
            {
                if (await Task.WhenAny(work, timer).ConfigureAwait(false) == work)
                {
                    content = await work.ConfigureAwait(false);
                }
                else
                {
                    timedOut = true;
                    workCancellation.Cancel();
                    _ = ObserveCancelledWorkAsync(work);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                cancelled = true;
                throw;
            }
            catch (ChatTransportException ex)
            {
                transportError = ex.Kind;
            }
            catch (JsonException ex)
            {
                parseError = ex.Message;
            }
            finally
            {
                timerCancellation.Cancel();
            }

            if (ct.IsCancellationRequested)
            {
                cancelled = true;
                ct.ThrowIfCancellationRequested();
            }

            if (content is null && network is not null && transportError is ChatErrorKind.Network or ChatErrorKind.Timeout)
            {
                if (network.Current.Sequence == startNetworkSeq)
                    await delay.DelayAsync(TimeSpan.FromSeconds(2), ct).ConfigureAwait(false);
                if (network.Current.Sequence != startNetworkSeq)
                {
                    cancelled = true;
                    return (null, Volatile.Read(ref progress.Usage), true);
                }
            }

            savedRecord = store.Save(request.SeriesKey, content is not null, content?.Background ?? "", content?.Glossary ?? [],
                new(useSearch, Volatile.Read(ref progress.SearchResults)), clock.UtcNow);
            LogContext(request.SeriesKey, content is null ? "failed" : "ready", start, progress.Searches, savedRecord.Glossary.Count);
            return (content is null ? null : savedRecord, Volatile.Read(ref progress.Usage), false);
        }
        finally
        {
            if (traces is not null)
            {
                SaveSeriesTrace(
                    request,
                    profile,
                    progress,
                    content,
                    savedRecord,
                    timedOut || cancelled,
                    transportError,
                    parseError ?? progress.GetParseError());
            }
        }
    }

    private async Task<ContextContent?> PrepareContentAsync(SeriesRequest request, ModelProfile profile, bool useSearch,
        PreparationProgress progress, CancellationToken ct)
    {
        var results = new List<SearchHit>();
        if (useSearch)
        {
            foreach (var query in Queries(request))
            {
                ct.ThrowIfCancellationRequested();
                var start = clock.UtcNow;
                var sw = Stopwatch.StartNew();
                Interlocked.Increment(ref progress.Searches);
                try
                {
                    var hits = await search.SearchAsync(query, 5, ct).ConfigureAwait(false);
                    sw.Stop();
                    results.AddRange(hits.Take(5));
                    Volatile.Write(ref progress.SearchResults, results.Count);
                    progress.AddSearch(new TraceSearch(query, hits.Count, sw.ElapsedMilliseconds, Failed: false));
                    LogSearch("200", start, hits.Count);
                }
                catch (ChatTransportException ex)
                {
                    sw.Stop();
                    progress.AddSearch(new TraceSearch(query, 0, sw.ElapsedMilliseconds, Failed: true));
                    LogSearch(ex.StatusCode?.ToString(CultureInfo.InvariantCulture) ?? "error", start, 0);
                }
            }
        }

        var body = JsonSerializer.Serialize(new
        {
            title = request.Title,
            year = request.Year,
            season = request.Season,
            tmdb = request.Facts is { } facts
                ? new
                {
                    title = facts.Title,
                    original_title = facts.OriginalTitle,
                    overview = facts.Overview is null ? null : Truncate(facts.Overview, 800),
                    characters = facts.Characters
                }
                : null,
            search_results = results.Select(hit => new { title = hit.Title, url = hit.Url, snippet = Truncate(hit.Snippet, 800) })
        });
        var maxTokens = Math.Min(profile.MaxOutputTokens, 8192 + ReasoningEfforts.ReserveTokens(profile.ReasoningEffort));
        var recorder = traces is not null ? new TraceRecorder(clock.UtcNow) : null;
        if (recorder is not null)
            progress.SetRecorder(recorder);

        ChatFinish? finish = null;
        var chatRequest = new ChatRequest(profile, SeriesContextPrompt.System, body, maxTokens, true)
        {
            Trace = recorder
        };
        await foreach (var update in transport.StreamAsync(chatRequest, ct).ConfigureAwait(false))
        {
            switch (update)
            {
                case ChatStreamUpdate.Content chunk:
                    progress.AppendContent(chunk.Text);
                    break;
                case ChatStreamUpdate.Completed completed:
                    finish = completed.Finish;
                    Volatile.Write(ref progress.Usage, completed.Usage);
                    progress.SetCompleted(completed);
                    break;
            }
        }
        if (finish != ChatFinish.Stop)
            return null;

        var parsed = Parse(progress.GetContent());
        if (parsed is null)
            progress.SetParseError("缺少 background 或 glossary 字段");
        return parsed;
    }

    private void SaveSeriesTrace(
        SeriesRequest request,
        ModelProfile profile,
        PreparationProgress progress,
        ContextContent? content,
        SeriesContextRecord? savedRecord,
        bool cancelled,
        ChatErrorKind? transportError,
        string? parseError)
    {
        try
        {
            var recorder = progress.GetRecorder();
            var completed = progress.GetCompleted();
            var rawContent = progress.GetContent();
            var searches = progress.GetSearches();

            TraceOutcome outcome;
            BatchFailureKind? failureKind = null;
            bool? parsed = null;
            if (cancelled)
            {
                outcome = TraceOutcome.Cancelled;
            }
            else if (content is not null)
            {
                outcome = TraceOutcome.Succeeded;
                parsed = true;
            }
            else
            {
                outcome = TraceOutcome.Failed;
                if (transportError.HasValue)
                    failureKind = BatchFailureKind.Transport;
                else if (parseError is not null)
                {
                    failureKind = BatchFailureKind.Unparsable;
                    parsed = false;
                }
                else if (completed is { Finish: ChatFinish.Length })
                    failureKind = BatchFailureKind.Truncated;
                else if (completed is { Finish: ChatFinish.ContentFilter })
                    failureKind = BatchFailureKind.ContentFilter;
                else if (completed is { Finish: ChatFinish.ToolCalls })
                    failureKind = BatchFailureKind.ToolCalls;
                else if (completed is not null && completed.Finish != ChatFinish.Stop)
                    failureKind = BatchFailureKind.UnknownFinish;
            }

            var record = new TraceRecord
            {
                FormatVersion = 1,
                Kind = TraceKind.Series,
                Video = null,
                RevisionId = null,
                BatchKey = null,
                BatchLabel = null,
                FirstCue = null,
                LastCue = null,
                Origin = null,
                SplitFrom = null,
                Attempt = 1,
                IsRepair = false,
                SentUtc = recorder?.SentUtc ?? progress.StartUtc,
                Config = new TraceConfig(
                    profile.Provider,
                    profile.BaseUrl.Host,
                    profile.Model,
                    string.IsNullOrEmpty(profile.ReasoningEffort) ? null : profile.ReasoningEffort,
                    TranslationPrompt.PromptVersion,
                    TranslationPrompt.OutputFormatVersion,
                    TranslationPrompt.GlossRuleVersion),
                Estimate = null,
                Composition = null,
                Request = recorder?.Request,
                Response = recorder?.BuildResponse(rawContent, completed),
                Result = new TraceResult(
                    outcome,
                    failureKind,
                    transportError,
                    parsed,
                    null,
                    0,
                    []),
                Series = new TraceSeries(
                    request.SeriesKey,
                    request.Title,
                    content is not null ? savedRecord?.Revision : null,
                    request.Facts is not null,
                    searches,
                    content?.Background,
                    content?.Glossary,
                    parseError)
            };

            traces!.Save(record);
        }
        catch (Exception ex)
        {
            log.Write("translation.trace", $"status=error kind={ex.GetType().Name}");
        }
    }

    private static ContextContent? Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || Field(root, "background") is not { } background ||
            !root.TryGetProperty("glossary", out var glossary) || glossary.ValueKind != JsonValueKind.Array)
            return null;

        var entries = new List<GlossaryEntry>();
        foreach (var item in glossary.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object || Field(item, "source") is not { Length: > 0 } source ||
                Field(item, "target") is not { Length: > 0 } target)
                continue;
            entries.Add(new(source, target, Field(item, "note")));
            if (entries.Count == 150)
                break;
        }
        return new(Truncate(background, 600), entries);
    }

    private static string? Field(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() : null;

    private static string Truncate(string text, int limit) => text.Length <= limit ? text : string.Concat(text.EnumerateRunes().Take(limit));

    private static IEnumerable<string> Queries(SeriesRequest request)
    {
        var year = request.Year?.ToString(CultureInfo.InvariantCulture);
        var titleWithYear = year is not null && !request.Title.EndsWith(" " + year, StringComparison.Ordinal)
            ? $"{request.Title} {year}" : request.Title;
        yield return $"{titleWithYear} 中文译名";
        yield return $"{request.Title} 角色 中文名";
        if (request.Season is { } season)
            yield return FormattableString.Invariant($"{request.Title} 第{season}季 中文");
    }

    private static async Task ObserveCancelledWorkAsync(Task<ContextContent?> work)
    {
        try { await work.ConfigureAwait(false); }
        catch (Exception ex) when (ex is OperationCanceledException or ChatTransportException or JsonException) { }
    }

    private void LogContext(string key, string status, DateTimeOffset start, int searches, int entries)
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..8];
        log.Write("series.context", FormattableString.Invariant($"key={hash} status={status} ms={Elapsed(start)} searches={searches} entries={entries}"));
    }

    private void LogSearch(string status, DateTimeOffset start, int results) =>
        log.Write("search.request", FormattableString.Invariant($"status={status} ms={Elapsed(start)} results={results}"));

    private long Elapsed(DateTimeOffset start) => Math.Max(0, (long)(clock.UtcNow - start).TotalMilliseconds);

    private sealed record ContextContent(string Background, IReadOnlyList<GlossaryEntry> Glossary);

    private sealed class PreparationProgress(DateTimeOffset startUtc)
    {
        private readonly object gate = new();
        private readonly List<TraceSearch> searches = [];
        private readonly StringBuilder content = new();
        private TraceRecorder? recorder;
        private ChatStreamUpdate.Completed? completed;
        private string? parseError;

        public DateTimeOffset StartUtc { get; } = startUtc;
        public int Searches;
        public int SearchResults;
        public ChatUsage? Usage;

        public void AddSearch(TraceSearch item)
        {
            lock (gate)
                searches.Add(item);
        }

        public IReadOnlyList<TraceSearch> GetSearches()
        {
            lock (gate)
                return searches.Count == 0 ? [] : searches.ToArray();
        }

        public void SetRecorder(TraceRecorder value)
        {
            lock (gate)
                recorder = value;
        }

        public TraceRecorder? GetRecorder()
        {
            lock (gate)
                return recorder;
        }

        public void AppendContent(string text)
        {
            lock (gate)
                content.Append(text);
        }

        public string GetContent()
        {
            lock (gate)
                return content.ToString();
        }

        public void SetCompleted(ChatStreamUpdate.Completed value)
        {
            lock (gate)
                completed = value;
        }

        public ChatStreamUpdate.Completed? GetCompleted()
        {
            lock (gate)
                return completed;
        }

        public void SetParseError(string value)
        {
            lock (gate)
                parseError = value;
        }

        public string? GetParseError()
        {
            lock (gate)
                return parseError;
        }
    }
}
