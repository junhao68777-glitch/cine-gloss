using System.Globalization;
using System.Text.Json;
using CineGloss.Core.Translation.Tracing;

namespace CineGloss.Presentation.Player.Translation.Trace;

public static class CompositionBand
{
    public static IReadOnlyList<CompositionSlice> For(TraceRecord record, out string total, out string note)
    {
        ArgumentNullException.ThrowIfNull(record);

        int totalTokens;
        if (record.Response?.Usage is { } usage)
        {
            totalTokens = usage.PromptTokens;
            total = string.Create(CultureInfo.InvariantCulture, $"共 {totalTokens:N0} tokens");
            note = "各部分按字符数估算占比，合计是服务返回的实际输入量。点一项可以看具体内容。";
        }
        else
        {
            totalTokens = record.Estimate?.EstimatedInput ?? 0;
            total = string.Create(CultureInfo.InvariantCulture, $"约 {totalTokens:N0} tokens（估算）");
            note = "服务没有返回用量，按发请求前的估算分摊。点一项可以看具体内容。";
        }

        var raw = new List<(TracePartKey Key, string Name, string Note, int Chars, int ColorIndex)>();

        if (record.Kind == TraceKind.Series || record.Composition is null)
        {
            var (sysChars, usrChars) = ExtractMessageLengths(record.Request?.Body);
            if (sysChars > 0)
                raw.Add((TracePartKey.System, "系统规则", "", sysChars, 1));
            if (usrChars > 0)
                raw.Add((TracePartKey.SeriesInput, "剧集资料", "片名、TMDB 资料、搜索结果", usrChars, 4));
        }
        else
        {
            var comp = record.Composition;
            if (comp.SystemChars > 0)
            {
                raw.Add((
                    TracePartKey.System,
                    "系统规则",
                    record.Config.ReferencePromptVersion is { } version
                        ? FormattableString.Invariant($"提示词 v{record.Config.PromptVersion} + 参考规则 v{version}")
                        : FormattableString.Invariant($"提示词 v{record.Config.PromptVersion}"),
                    comp.SystemChars,
                    1));
            }

            var usedUserChars = 0;
            foreach (var p in comp.Parts)
            {
                if (p.Count <= 0 || p.Length <= 0)
                    continue;
                usedUserChars += p.Length;
                var (key, name, partNote, color) = p.Name switch
                {
                    TracePartName.SeriesBackground => (TracePartKey.Background, "剧集背景", "整部剧共用", 9),
                    TracePartName.Glossary => (TracePartKey.Glossary, "人名术语对照表", string.Create(CultureInfo.InvariantCulture, $"{p.Count} 项"), 3),
                    TracePartName.ContextBefore => (TracePartKey.Before, "前文", string.Create(CultureInfo.InvariantCulture, $"{p.Count} 条"), 4),
                    TracePartName.Items => (TracePartKey.Items, "本批原文", string.Create(CultureInfo.InvariantCulture, $"{p.Count} 条"), 5),
                    TracePartName.ContextAfter => (TracePartKey.After, "后文", string.Create(CultureInfo.InvariantCulture, $"{p.Count} 条"), 6),
                    TracePartName.Reference => (TracePartKey.Reference, "参考译文", FormattableString.Invariant($"本批时间段里的 {p.Count} 句官方中文"), 8),
                    _ => (TracePartKey.Json, "", "", 7)
                };
                if (!string.IsNullOrEmpty(name))
                    raw.Add((key, name, partNote, p.Length, color));
            }

            var jsonChars = Math.Max(0, comp.UserChars - usedUserChars);
            if (jsonChars > 0)
                raw.Add((TracePartKey.Json, "JSON 结构和字段名", "花括号、字段名、引号", jsonChars, 7));
        }

        if (raw.Count == 0 || totalTokens <= 0)
            return [];

        var totalChars = raw.Sum(r => (long)r.Chars);
        if (totalChars <= 0)
            return [];

        var floors = new int[raw.Count];
        var remainders = new (int Index, double Rem)[raw.Count];
        var sum = 0;
        for (var i = 0; i < raw.Count; i++)
        {
            var exact = (double)raw[i].Chars / totalChars * totalTokens;
            floors[i] = (int)Math.Floor(exact);
            remainders[i] = (i, exact - floors[i]);
            sum += floors[i];
        }

        var leftover = totalTokens - sum;
        Array.Sort(remainders, (a, b) => b.Rem.CompareTo(a.Rem));
        for (var i = 0; i < leftover && i < remainders.Length; i++)
            floors[remainders[i].Index]++;

        var slices = new List<CompositionSlice>(raw.Count);
        for (var i = 0; i < raw.Count; i++)
        {
            if (floors[i] <= 0)
                continue;
            var r = raw[i];
            slices.Add(new CompositionSlice(r.Key, r.Name, r.Note, floors[i], r.ColorIndex));
        }
        return slices;
    }

    private static (int SystemChars, int UserChars) ExtractMessageLengths(string? body)
    {
        if (string.IsNullOrEmpty(body))
            return (0, 0);
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (!doc.RootElement.TryGetProperty("messages", out var msgs) || msgs.ValueKind != JsonValueKind.Array)
                return (0, 0);
            int sys = 0, usr = 0;
            foreach (var m in msgs.EnumerateArray())
            {
                if (m.ValueKind != JsonValueKind.Object)
                    continue;
                var role = m.TryGetProperty("role", out var r) && r.ValueKind == JsonValueKind.String ? r.GetString() : null;
                var content = m.TryGetProperty("content", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() : null;
                if (role == "system") sys += content?.Length ?? 0;
                else if (role == "user") usr += content?.Length ?? 0;
            }
            return (sys, usr);
        }
        catch (JsonException)
        {
            return (0, 0);
        }
    }
}
