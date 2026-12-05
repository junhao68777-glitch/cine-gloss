using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Requests;

namespace CineGloss.Core.Translation.Batching;

public enum TranslationRowKind
{
    Cached,
    Batch
}

public sealed record TranslationRow(
    string Label,
    int FirstCue,
    int LastCue,
    TranslationRowKind Kind,
    IReadOnlyList<int> CueIds);

public static class BatchPlanner
{
    public static IReadOnlyList<TranslationRow> Plan(
        IReadOnlyList<Cue> cues,
        IReadOnlySet<int> done,
        int startCue,
        BatchLimits limits,
        int fixedInputTokens)
    {
        ArgumentNullException.ThrowIfNull(cues);
        ArgumentNullException.ThrowIfNull(done);
        ArgumentNullException.ThrowIfNull(limits);

        if (cues.Count == 0)
            return [];

        var cueByIndex = new Dictionary<int, Cue>(cues.Count);
        var cuePosByIndex = new Dictionary<int, int>(cues.Count);
        for (var i = 0; i < cues.Count; i++)
        {
            cueByIndex[cues[i].Index] = cues[i];
            cuePosByIndex[cues[i].Index] = i;
        }

        var rawRows = new List<(int FirstCue, int LastCue, TranslationRowKind Kind, List<int> Ids)>();
        var missingRuns = new List<List<int>>();

        var idx = 0;
        while (idx < cues.Count)
        {
            var isDone = done.Contains(cues[idx].Index) || TranslationItems.IsPassthrough(cues[idx].Text);
            if (isDone)
            {
                var ids = new List<int>();
                while (idx < cues.Count && (done.Contains(cues[idx].Index) || TranslationItems.IsPassthrough(cues[idx].Text)))
                {
                    ids.Add(cues[idx].Index);
                    idx++;
                }
                rawRows.Add((ids[0], ids[^1], TranslationRowKind.Cached, ids));
            }
            else
            {
                var ids = new List<int>();
                while (idx < cues.Count && !done.Contains(cues[idx].Index) && !TranslationItems.IsPassthrough(cues[idx].Text))
                {
                    ids.Add(cues[idx].Index);
                    idx++;
                }
                missingRuns.Add(ids);
            }
        }

        if (missingRuns.Count > 0)
        {
            var startPos = Math.Clamp(startCue, 0, cues[^1].Index);
            var afterRuns = new List<List<int>>();
            var beforeRuns = new List<List<int>>();

            foreach (var run in missingRuns)
            {
                if (run[^1] < startPos)
                {
                    beforeRuns.Add(run);
                }
                else if (run[0] >= startPos)
                {
                    afterRuns.Add(run);
                }
                else
                {
                    var splitAt = run.FindIndex(id => id >= startPos);
                    if (splitAt > 0)
                    {
                        beforeRuns.Add(run.GetRange(0, splitAt));
                        afterRuns.Add(run.GetRange(splitAt, run.Count - splitAt));
                    }
                    else
                    {
                        afterRuns.Add(run);
                    }
                }
            }

            var orderedRuns = new List<List<int>>(afterRuns.Count + beforeRuns.Count);
            orderedRuns.AddRange(afterRuns);
            orderedRuns.AddRange(beforeRuns);

            var isFirstBatch = true;
            foreach (var run in orderedRuns)
            {
                var cursor = 0;
                while (cursor < run.Count)
                {
                    var limit = isFirstBatch ? limits.FirstBatchSize : limits.BatchSize;
                    var count = ComputeBatchCount(run, cursor, limit, cues, cuePosByIndex, limits, fixedInputTokens);
                    var slice = run.GetRange(cursor, count);
                    rawRows.Add((slice[0], slice[^1], TranslationRowKind.Batch, slice));
                    cursor += count;
                    isFirstBatch = false;
                }
            }
        }

        rawRows.Sort((a, b) => a.FirstCue.CompareTo(b.FirstCue));

        var result = new List<TranslationRow>(rawRows.Count);
        for (var i = 0; i < rawRows.Count; i++)
        {
            var r = rawRows[i];
            result.Add(new TranslationRow((i + 1).ToString(), r.FirstCue, r.LastCue, r.Kind, r.Ids));
        }

        return result;
    }

    public static IReadOnlyList<TranslationRow> PriorityOrder(IReadOnlyList<TranslationRow> rows, int positionCue)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var batches = rows.Where(r => r.Kind == TranslationRowKind.Batch).ToList();
        if (batches.Count <= 1)
            return batches;

        var startIndex = batches.FindIndex(r => r.LastCue >= positionCue);
        if (startIndex <= 0)
            return batches;

        var ordered = new List<TranslationRow>(batches.Count);
        for (var i = startIndex; i < batches.Count; i++)
            ordered.Add(batches[i]);
        for (var i = 0; i < startIndex; i++)
            ordered.Add(batches[i]);
        return ordered;
    }

    public static (TranslationRow A, TranslationRow B) Split(TranslationRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.CueIds.Count < 2)
            throw new InvalidOperationException("Cannot split a batch with fewer than 2 cues.");

        var mid = row.CueIds.Count / 2;
        var aIds = row.CueIds.Take(mid).ToArray();
        var bIds = row.CueIds.Skip(mid).ToArray();
        var a = new TranslationRow(row.Label + "a", aIds[0], aIds[^1], TranslationRowKind.Batch, aIds);
        var b = new TranslationRow(row.Label + "b", bIds[0], bIds[^1], TranslationRowKind.Batch, bIds);
        return (a, b);
    }

    private static int ComputeBatchCount(
        List<int> run,
        int cursor,
        int configLimit,
        IReadOnlyList<Cue> cues,
        Dictionary<int, int> cuePosByIndex,
        BatchLimits limits,
        int fixedInputTokens)
    {
        var remaining = run.Count - cursor;
        var availableOutput = limits.MaxOutputTokens - limits.ThinkingReserve - 256;
        var maxByOutput = availableOutput > 0 && limits.OutputPerCue > 0
            ? Math.Max(1, (int)Math.Floor(availableOutput / (1.5 * limits.OutputPerCue)))
            : 1;

        var maxCandidates = Math.Min(remaining, Math.Min(Math.Max(1, configLimit), maxByOutput));

        var firstPos = cuePosByIndex[run[cursor]];
        var beforeStart = Math.Max(0, firstPos - limits.ContextCues);
        var beforeTokens = 0;
        for (var i = beforeStart; i < firstPos; i++)
            beforeTokens += TokenEstimator.InputTokens(cues[i].Text);

        var batchInputTokens = 0;
        var referenceTokens = (int)Math.Ceiling(limits.ReferencePerCue);
        var chosen = 0;
        for (var n = 1; n <= maxCandidates; n++)
        {
            var cuePos = cuePosByIndex[run[cursor + n - 1]];
            batchInputTokens += TokenEstimator.InputTokens(cues[cuePos].Text) + referenceTokens;

            var afterEnd = Math.Min(cues.Count - 1, cuePos + limits.ContextCues);
            var afterTokens = 0;
            for (var i = cuePos + 1; i <= afterEnd; i++)
                afterTokens += TokenEstimator.InputTokens(cues[i].Text);

            var maxOutputReserve = TokenEstimator.MaxTokens(n, limits);
            var totalNeeded = fixedInputTokens + beforeTokens + batchInputTokens + afterTokens + maxOutputReserve;
            if (totalNeeded <= limits.ContextTokens)
            {
                chosen = n;
            }
            else
            {
                break;
            }
        }

        return Math.Max(1, chosen);
    }
}
