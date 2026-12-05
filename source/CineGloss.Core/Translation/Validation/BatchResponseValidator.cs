using System.Text.Json;
using CineGloss.Core.Translation.Tracing;

namespace CineGloss.Core.Translation.Validation;

public enum CueFailureReason
{
    Missing,
    Duplicate,
    EmptyTranslation,
    MarkupMismatch,
    LineBreakMismatch,
    InvalidGlosses
}

public sealed record CueFailure(int CueIndex, CueFailureReason Reason);

public sealed record BatchValidation(
    bool Parsed,
    IReadOnlyList<CueResult> Accepted,
    IReadOnlyList<CueFailure> Failed,
    int ExtraIds,
    int GlossCapHits)
{
    public IReadOnlyList<TraceCue> Reports { get; init; } = [];
    public int ItemCount { get; init; }
}

public sealed class BatchResponseValidator(GlossFilter filter)
{
    public BatchValidation Validate(string content, IReadOnlyList<TranslationItem> items, bool readSource = true)
    {
        ArgumentNullException.ThrowIfNull(items);

        if (string.IsNullOrWhiteSpace(content))
            return new BatchValidation(false, [], [], 0, 0);

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(content);
        }
        catch (JsonException)
        {
            return new BatchValidation(false, [], [], 0, 0);
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("items", out var itemsElement) ||
                itemsElement.ValueKind != JsonValueKind.Array)
            {
                return new BatchValidation(false, [], [], 0, 0);
            }

            var itemCount = itemsElement.GetArrayLength();
            var expectedById = items.ToDictionary(i => i.Id);
            var seenCounts = new Dictionary<int, int>(items.Count);
            var rawEntries = new Dictionary<int, JsonElement>(items.Count);
            var extraIds = 0;

            foreach (var entry in itemsElement.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object ||
                    !entry.TryGetProperty("id", out var idEl) ||
                    idEl.ValueKind != JsonValueKind.Number ||
                    !idEl.TryGetInt32(out var id))
                {
                    extraIds++;
                    continue;
                }

                if (!expectedById.ContainsKey(id))
                {
                    extraIds++;
                    continue;
                }

                seenCounts[id] = seenCounts.TryGetValue(id, out var c) ? c + 1 : 1;
                rawEntries[id] = entry;
            }

            var accepted = new List<CueResult>(items.Count);
            var failed = new List<CueFailure>();
            var reports = new List<TraceCue>(items.Count);
            var glossCapHits = 0;

            foreach (var expected in items)
            {
                var normSource = expected.Text.ReplaceLineEndings("\n");
                var sourceLines = CountLineBreaks(normSource) + 1;

                if (!seenCounts.TryGetValue(expected.Id, out var count))
                {
                    failed.Add(new CueFailure(expected.Id, CueFailureReason.Missing));
                    reports.Add(new TraceCue(
                        expected.Id,
                        CueOutcome.Missing,
                        CueFailureReason.Missing,
                        null,
                        null,
                        sourceLines,
                        null,
                        [],
                        []));
                    continue;
                }

                if (count > 1)
                {
                    failed.Add(new CueFailure(expected.Id, CueFailureReason.Duplicate));
                    reports.Add(new TraceCue(
                        expected.Id,
                        CueOutcome.Invalid,
                        CueFailureReason.Duplicate,
                        null,
                        null,
                        sourceLines,
                        null,
                        [],
                        []));
                    continue;
                }

                var entry = rawEntries[expected.Id];
                var source = readSource ? ReadSource(entry) : CueSource.Unmarked;
                if (!entry.TryGetProperty("translation", out var transEl) ||
                    transEl.ValueKind != JsonValueKind.String)
                {
                    failed.Add(new CueFailure(expected.Id, CueFailureReason.EmptyTranslation));
                    reports.Add(new TraceCue(
                        expected.Id,
                        CueOutcome.Invalid,
                        CueFailureReason.EmptyTranslation,
                        null,
                        null,
                        sourceLines,
                        null,
                        [],
                        []) { Source = source });
                    continue;
                }

                var rawTranslation = transEl.GetString() ?? string.Empty;
                var normTranslation = rawTranslation.ReplaceLineEndings("\n");
                var transLines = CountLineBreaks(normTranslation) + 1;

                if (!string.IsNullOrWhiteSpace(expected.Text) && string.IsNullOrWhiteSpace(rawTranslation))
                {
                    failed.Add(new CueFailure(expected.Id, CueFailureReason.EmptyTranslation));
                    reports.Add(new TraceCue(
                        expected.Id,
                        CueOutcome.Invalid,
                        CueFailureReason.EmptyTranslation,
                        rawTranslation,
                        null,
                        sourceLines,
                        transLines,
                        [],
                        []) { Source = source });
                    continue;
                }

                var sourceTokens = MarkupTokens.Of(expected.Text);
                var transTokens = MarkupTokens.Of(rawTranslation);
                if (!sourceTokens.SequenceEqual(transTokens, StringComparer.Ordinal))
                {
                    failed.Add(new CueFailure(expected.Id, CueFailureReason.MarkupMismatch));
                    reports.Add(new TraceCue(
                        expected.Id,
                        CueOutcome.Invalid,
                        CueFailureReason.MarkupMismatch,
                        rawTranslation,
                        null,
                        sourceLines,
                        transLines,
                        [],
                        []) { Source = source });
                    continue;
                }

                var repaired = LineBreakRepair.Repair(expected.Text, rawTranslation);
                var expectedBreaks = CountLineBreaks(normSource);
                var actualBreaks = CountLineBreaks(repaired);
                if (expectedBreaks != actualBreaks &&
                    !LineBreakRepair.HasMatchingSpeakerTurns(normSource, repaired))
                {
                    failed.Add(new CueFailure(expected.Id, CueFailureReason.LineBreakMismatch));
                    reports.Add(new TraceCue(
                        expected.Id,
                        CueOutcome.Invalid,
                        CueFailureReason.LineBreakMismatch,
                        rawTranslation,
                        null,
                        sourceLines,
                        transLines,
                        [],
                        []) { Source = source });
                    continue;
                }

                var wasRepaired = !string.Equals(repaired, normTranslation, StringComparison.Ordinal);

                if (!TryParseGlosses(entry, out var rawGlosses))
                {
                    failed.Add(new CueFailure(expected.Id, CueFailureReason.InvalidGlosses));
                    reports.Add(new TraceCue(
                        expected.Id,
                        CueOutcome.Invalid,
                        CueFailureReason.InvalidGlosses,
                        rawTranslation,
                        wasRepaired ? repaired : null,
                        sourceLines,
                        transLines,
                        [],
                        []) { Source = source });
                    continue;
                }

                var filterResult = filter.FilterDetailed(expected.Text, rawGlosses, expected.Unlisted);
                if (filterResult.CapHit)
                    glossCapHits++;

                accepted.Add(new CueResult(expected.Id, repaired, filterResult.Kept) { Source = source });
                var traceKept = filterResult.Kept.Count == 0
                    ? Array.Empty<TraceGloss>()
                    : filterResult.Kept.Select(g => new TraceGloss(g.Term, g.Meaning)).ToArray();
                reports.Add(new TraceCue(
                    expected.Id,
                    wasRepaired ? CueOutcome.Repaired : CueOutcome.Accepted,
                    null,
                    rawTranslation,
                    wasRepaired ? repaired : null,
                    sourceLines,
                    transLines,
                    traceKept,
                    filterResult.Dropped) { Source = source });
            }

            return new BatchValidation(true, accepted, failed, extraIds, glossCapHits)
            {
                Reports = reports,
                ItemCount = itemCount
            };
        }
    }

    private static CueSource ReadSource(JsonElement entry) =>
        entry.TryGetProperty("source", out var source) && source.ValueKind == JsonValueKind.String
            ? source.GetString() switch { "official" => CueSource.Official, "own" => CueSource.Own, _ => CueSource.Unmarked }
            : CueSource.Unmarked;

    private static int CountLineBreaks(string text)
    {
        var count = 0;
        foreach (var ch in text)
        {
            if (ch == '\n')
                count++;
        }
        return count;
    }

    private static bool TryParseGlosses(JsonElement entry, out List<Gloss> glosses)
    {
        glosses = [];
        if (!entry.TryGetProperty("glosses", out var glossesEl) ||
            glossesEl.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (var item in glossesEl.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object ||
                !item.TryGetProperty("term", out var termEl) ||
                termEl.ValueKind != JsonValueKind.String ||
                !item.TryGetProperty("meaning", out var meaningEl) ||
                meaningEl.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            var term = termEl.GetString()?.Trim();
            var meaning = meaningEl.GetString()?.Trim();
            if (string.IsNullOrEmpty(term) || string.IsNullOrEmpty(meaning))
                return false;

            glosses.Add(new Gloss(term, meaning));
        }

        return true;
    }
}
