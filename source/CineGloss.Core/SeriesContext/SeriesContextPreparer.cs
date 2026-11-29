using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;

namespace CineGloss.Core.SeriesContext;

public sealed class SeriesContextPreparer(IChatTransport transport, ISearchProvider search, ISeriesContextStore store,
    ISettingsStore settings, IDelay delay, IClock clock, IAppLog log)
{
    public static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(60);

    public async Task<SeriesContextRecord?> PrepareAsync(SeriesRequest request, ModelProfile profile, bool allowSearch, CancellationToken ct) =>
        (await PrepareWithUsageAsync(request, profile, allowSearch, ct).ConfigureAwait(false)).Record;

    internal async Task<(SeriesContextRecord? Record, ChatUsage? Usage)> PrepareWithUsageAsync(
        SeriesRequest request, ModelProfile profile, bool allowSearch, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var start = clock.UtcNow;
        if (SeriesRequests.LatestReady(store, request) is { } existing)
        {
            LogContext(request.SeriesKey, "reused", start, 0, existing.Glossary.Count);
            return (existing, null);
        }

        using var workCancellation = CancellationTokenSource.CreateLinkedTokenSource(ct);
        using var timerCancellation = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var useSearch = allowSearch && settings.Current.Translation.WebSearch && profile.Provider == ChatProvider.DeepSeek;
        var progress = new PreparationProgress();
        var timer = delay.DelayAsync(TimeLimit, timerCancellation.Token);
        var work = PrepareContentAsync(request, profile, useSearch, progress, workCancellation.Token);
        ContextContent? content = null;
        try
        {
            if (await Task.WhenAny(work, timer).ConfigureAwait(false) == work)
                content = await work.ConfigureAwait(false);
            else
            {
                workCancellation.Cancel();
                _ = ObserveCancelledWorkAsync(work);
            }
        }
        catch (Exception ex) when (ex is ChatTransportException or JsonException)
        {
            // Translation can proceed without this optional background.
        }
        finally
        {
            timerCancellation.Cancel();
        }

        ct.ThrowIfCancellationRequested();
        var record = store.Save(request.SeriesKey, content is not null, content?.Background ?? "", content?.Glossary ?? [],
            new(useSearch, Volatile.Read(ref progress.SearchResults)), clock.UtcNow);
        LogContext(request.SeriesKey, content is null ? "failed" : "ready", start, progress.Searches, record.Glossary.Count);
        return (content is null ? null : record, Volatile.Read(ref progress.Usage));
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
                Interlocked.Increment(ref progress.Searches);
                try
                {
                    var hits = await search.SearchAsync(query, 5, ct).ConfigureAwait(false);
                    results.AddRange(hits.Take(5));
                    Volatile.Write(ref progress.SearchResults, results.Count);
                    LogSearch("200", start, hits.Count);
                }
                catch (ChatTransportException ex)
                {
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
        var response = new StringBuilder();
        ChatFinish? finish = null;
        await foreach (var update in transport.StreamAsync(new(profile, SeriesContextPrompt.System, body, maxTokens, true), ct).ConfigureAwait(false))
        {
            switch (update)
            {
                case ChatStreamUpdate.Content chunk:
                    response.Append(chunk.Text);
                    break;
                case ChatStreamUpdate.Completed completed:
                    finish = completed.Finish;
                    Volatile.Write(ref progress.Usage, completed.Usage);
                    break;
            }
        }
        return finish == ChatFinish.Stop ? Parse(response.ToString()) : null;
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
    private sealed class PreparationProgress
    {
        public int Searches;
        public int SearchResults;
        public ChatUsage? Usage;
    }
}
