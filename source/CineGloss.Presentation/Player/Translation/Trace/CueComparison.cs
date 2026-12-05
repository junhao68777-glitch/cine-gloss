using System.Globalization;
using System.Text.Json;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Tracing;

namespace CineGloss.Presentation.Player.Translation.Trace;

public static class CueComparison
{
    public static (IReadOnlyList<CueRow> Before, IReadOnlyList<CueRow> Items, IReadOnlyList<CueRow> After, string ItemsGroupLabel) Build(TraceRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        var (beforeRaw, itemsRaw, afterRaw) = ParseUserCues(record.Request?.Body);
        var before = beforeRaw.Select(MakeContextRow).ToArray();
        var after = afterRaw.Select(MakeContextRow).ToArray();

        var reportById = record.Result.Cues.ToDictionary(c => c.CueIndex);
        var referenceById = record.Reference?.Lines.ToDictionary(line => line.Rid);
        var merged = new List<(int Id, CueRow Row)>(itemsRaw.Count + (record.Composition?.NotSent.Count ?? 0));

        foreach (var item in itemsRaw)
        {
            reportById.TryGetValue(item.Id, out var report);
            var row = BuildSentRow(record, item, report);
            if (referenceById is not null)
                row = WithReference(row, report, referenceById);
            merged.Add((item.Id, row));
        }

        var notSentList = record.Composition?.NotSent ?? [];
        foreach (var ns in notSentList)
            merged.Add((ns.CueIndex, BuildNotSentRow(ns)));

        merged.Sort((a, b) => a.Id.CompareTo(b.Id));
        var rows = merged.Select(m => m.Row).ToArray();

        var label = BuildGroupLabel(itemsRaw.Count, notSentList);
        return (before, rows, after, label);
    }

    private static CueRow WithReference(CueRow row, TraceCue? report, IReadOnlyDictionary<int, TraceReferenceLine> referenceById)
    {
        var lines = new List<(string Rid, string Text)>();
        foreach (var rid in report?.Refs ?? [])
        {
            if (referenceById.TryGetValue(rid, out var line))
                lines.Add((FormattableString.Invariant($"rid {rid}"), line.Text));
        }
        var (tag, style) = report?.Source switch
        {
            CueSource.Official => ("沿用官方", "official"),
            CueSource.Own => ("自己翻", "own"),
            _ => ("未标注", "unk"),
        };
        return row with { ReferenceLines = lines, ShowNoReference = lines.Count == 0, SourceTag = tag, SourceStyle = style };
    }

    private static CueRow MakeContextRow((int Id, string Text) cue) =>
        new(
            (cue.Id + 1).ToString(CultureInfo.InvariantCulture),
            cue.Text,
            [],
            null,
            null,
            [],
            "只供理解",
            "wait",
            null,
            CueRowTone.Context,
            NeedsAttention: false,
            HasGlosses: false);

    private static CueRow BuildNotSentRow(TraceNotSent ns)
    {
        var isNoLetters = ns.Reason == NotSentReason.NoLetters;
        return new CueRow(
            (ns.CueIndex + 1).ToString(CultureInfo.InvariantCulture),
            ns.Text,
            [],
            isNoLetters ? ns.Text : null,
            null,
            [],
            "未发送",
            "wait",
            isNoLetters
                ? "不含字母（如只有音乐符号），直接用原文作译文"
                : "第 1 次尝试已合格，修补请求不重发",
            CueRowTone.Normal,
            NeedsAttention: false,
            HasGlosses: false);
    }

    private static CueRow BuildSentRow(TraceRecord record, (int Id, string Text, IReadOnlyList<string> Unlisted) item, TraceCue? report)
    {
        var num = (item.Id + 1).ToString(CultureInfo.InvariantCulture);
        if (report is null)
        {
            return new CueRow(
                num, item.Text, item.Unlisted, null, null, [],
                "未收到", "wait", null, CueRowTone.Normal, NeedsAttention: false, HasGlosses: false);
        }

        var chips = new List<GlossChip>(report.Kept.Count + report.Dropped.Count);
        foreach (var g in report.Kept)
            chips.Add(new GlossChip(g.Term, g.Meaning, Dropped: false, Unlisted: MatchesUnlisted(g.Term, item.Unlisted)));
        foreach (var d in report.Dropped)
            chips.Add(new GlossChip(d.Term, d.Meaning, Dropped: true, Unlisted: MatchesUnlisted(d.Term, item.Unlisted)));

        var hasDropped = report.Dropped.Count > 0;
        var droppedNote = hasDropped
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"丢弃 {report.Dropped.Count} 项：{string.Join("、", report.Dropped.Select(d => $"{d.Term}（{TraceTimeline.DropReasonText(d.Reason)}）"))}")
            : null;

        string resultText;
        string resultStyle;
        string? resultNote;
        CueRowTone tone;
        bool needsAttention;

        switch (report.Outcome)
        {
            case CueOutcome.Accepted:
                resultText = "合格";
                resultStyle = "ok";
                resultNote = droppedNote;
                tone = hasDropped ? CueRowTone.Flag : CueRowTone.Normal;
                needsAttention = hasDropped;
                break;
            case CueOutcome.Repaired:
                resultText = "已修复";
                resultStyle = "warn";
                var repairNote = string.Create(
                    CultureInfo.InvariantCulture,
                    $"模型返回 {report.TranslationLines ?? 0} 行，原文 {report.SourceLines} 行，已自动修复换行");
                resultNote = droppedNote is null ? repairNote : $"{repairNote}；{droppedNote}";
                tone = CueRowTone.Flag;
                needsAttention = true;
                break;
            case CueOutcome.Missing:
                resultText = "缺失";
                resultStyle = "bad";
                resultNote = record.Result.Outcome == TraceOutcome.RepairNext
                    ? string.Create(CultureInfo.InvariantCulture, $"回复里没有这一条，转入第 {record.Attempt + 1} 次修补请求")
                    : "回复里没有这一条";
                tone = CueRowTone.Missing;
                needsAttention = true;
                break;
            default:
                resultText = "不合格";
                resultStyle = "bad";
                resultNote = TraceTimeline.InvalidReasonText(report.FailureReason);
                tone = CueRowTone.Missing;
                needsAttention = true;
                break;
        }

        return new CueRow(
            num,
            item.Text,
            item.Unlisted,
            report.Translation,
            report.RepairedTranslation,
            chips,
            resultText,
            resultStyle,
            resultNote,
            tone,
            needsAttention,
            chips.Count > 0);
    }

    private static bool MatchesUnlisted(string term, IReadOnlyList<string> unlisted)
    {
        foreach (var word in unlisted)
        {
            if (term.Contains(word, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static string BuildGroupLabel(int sentCount, IReadOnlyList<TraceNotSent> notSent)
    {
        if (notSent.Count == 0)
            return string.Create(CultureInfo.InvariantCulture, $"本批 · {sentCount} 条要翻译");

        var nums = notSent.Select(n => (n.CueIndex + 1).ToString(CultureInfo.InvariantCulture)).ToArray();
        var numPart = nums.Length <= 5
            ? $"第 {string.Join("、", nums)} 条"
            : string.Create(CultureInfo.InvariantCulture, $"第 {string.Join("、", nums.Take(5))} 等 {nums.Length} 条");
        return string.Create(CultureInfo.InvariantCulture, $"本批 · {sentCount} 条要翻译（{numPart}未发送）");
    }

    private static (List<(int Id, string Text)> Before, List<(int Id, string Text, IReadOnlyList<string> Unlisted)> Items, List<(int Id, string Text)> After)
        ParseUserCues(string? requestBody)
    {
        var before = new List<(int, string)>();
        var items = new List<(int, string, IReadOnlyList<string>)>();
        var after = new List<(int, string)>();

        var userContent = TraceRequestParts.ExtractMessageContent(requestBody, "user");
        if (string.IsNullOrEmpty(userContent))
            return (before, items, after);

        try
        {
            using var doc = JsonDocument.Parse(userContent);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return (before, items, after);

            ReadSimpleCues(root, "context_before", before);
            ReadSimpleCues(root, "context_after", after);

            if (root.TryGetProperty("items", out var itemsEl) && itemsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in itemsEl.EnumerateArray())
                {
                    if (entry.ValueKind != JsonValueKind.Object ||
                        !entry.TryGetProperty("id", out var idEl) || !idEl.TryGetInt32(out var id) ||
                        !entry.TryGetProperty("text", out var textEl) || textEl.ValueKind != JsonValueKind.String)
                    {
                        continue;
                    }

                    IReadOnlyList<string> unlisted = [];
                    if (entry.TryGetProperty("unlisted", out var uEl) && uEl.ValueKind == JsonValueKind.Array)
                    {
                        var list = new List<string>();
                        foreach (var w in uEl.EnumerateArray())
                        {
                            if (w.ValueKind == JsonValueKind.String && w.GetString() is { Length: > 0 } s)
                                list.Add(s);
                        }
                        unlisted = list;
                    }
                    items.Add((id, textEl.GetString() ?? "", unlisted));
                }
            }
        }
        catch (JsonException)
        {
            // Return whatever was parsed.
        }

        return (before, items, after);
    }

    private static void ReadSimpleCues(JsonElement root, string name, List<(int Id, string Text)> dest)
    {
        if (!root.TryGetProperty(name, out var arr) || arr.ValueKind != JsonValueKind.Array)
            return;
        foreach (var entry in arr.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.Object &&
                entry.TryGetProperty("id", out var idEl) && idEl.TryGetInt32(out var id) &&
                entry.TryGetProperty("text", out var textEl) && textEl.ValueKind == JsonValueKind.String)
            {
                dest.Add((id, textEl.GetString() ?? ""));
            }
        }
    }
}
