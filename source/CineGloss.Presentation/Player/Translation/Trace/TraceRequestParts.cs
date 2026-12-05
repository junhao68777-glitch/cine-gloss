using System.Globalization;
using System.Text.Json;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Tracing;

namespace CineGloss.Presentation.Player.Translation.Trace;

public static class TraceRequestParts
{
    public static (
        IReadOnlyList<RequestPart> Parts,
        string SystemPrompt,
        string? Background,
        IReadOnlyList<GlossaryEntry> Glossary,
        IReadOnlyList<ParamRow> Params) For(TraceRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        var body = record.Request?.Body;
        var systemPrompt = ExtractMessageContent(body, "system") ?? "";
        var userContent = ExtractMessageContent(body, "user");

        string? background = null;
        var glossary = new List<GlossaryEntry>();
        if (!string.IsNullOrEmpty(userContent))
        {
            try
            {
                using var userDoc = JsonDocument.Parse(userContent);
                var root = userDoc.RootElement;
                if (root.ValueKind == JsonValueKind.Object)
                {
                    if (root.TryGetProperty("series_background", out var bgEl) && bgEl.ValueKind == JsonValueKind.String)
                    {
                        var bg = bgEl.GetString();
                        if (!string.IsNullOrEmpty(bg))
                            background = bg;
                    }
                    if (root.TryGetProperty("glossary", out var glEl) && glEl.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in glEl.EnumerateArray())
                        {
                            if (item.ValueKind != JsonValueKind.Object)
                                continue;
                            var src = item.TryGetProperty("source", out var sEl) && sEl.ValueKind == JsonValueKind.String ? sEl.GetString() : null;
                            var tgt = item.TryGetProperty("target", out var tEl) && tEl.ValueKind == JsonValueKind.String ? tEl.GetString() : null;
                            if (!string.IsNullOrEmpty(src) && !string.IsNullOrEmpty(tgt))
                                glossary.Add(new GlossaryEntry(src, tgt, null));
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // Ignore malformed user JSON.
            }
        }

        var parts = new List<RequestPart>
        {
            new(
                TracePartKey.System,
                "系统规则",
                string.Create(CultureInfo.InvariantCulture, $"提示词 v{record.Config.PromptVersion} · {systemPrompt.Length:N0} 字符"),
                systemPrompt.Length > 0),
            new(
                TracePartKey.Background,
                "剧集背景",
                string.IsNullOrEmpty(background) ? "这次没有剧集背景" : "整部剧共用 · 防剧透",
                !string.IsNullOrEmpty(background)),
            new(
                TracePartKey.Glossary,
                "人名术语对照表",
                glossary.Count == 0 ? "这次没有对照表" : string.Create(CultureInfo.InvariantCulture, $"{glossary.Count} 项"),
                glossary.Count > 0),
            new(
                TracePartKey.Json,
                "请求参数",
                "模型、输出上限、思考强度",
                true)
        };

        if (record.Reference is { } reference)
            parts.Insert(parts.Count - 1, new RequestPart(TracePartKey.Reference, "官方参考译文",
                FormattableString.Invariant($"{reference.Lines.Count} 句 · {reference.TrackLabel}"), true));

        var paramRows = ExtractParams(body, record);
        return (parts, systemPrompt, background, glossary, paramRows);
    }

    internal static string? ExtractMessageContent(string? requestBody, string role)
    {
        if (string.IsNullOrEmpty(requestBody))
            return null;
        try
        {
            using var doc = JsonDocument.Parse(requestBody);
            if (!doc.RootElement.TryGetProperty("messages", out var msgs) || msgs.ValueKind != JsonValueKind.Array)
                return null;
            foreach (var msg in msgs.EnumerateArray())
            {
                if (msg.ValueKind == JsonValueKind.Object &&
                    msg.TryGetProperty("role", out var rEl) &&
                    rEl.ValueKind == JsonValueKind.String &&
                    string.Equals(rEl.GetString(), role, StringComparison.Ordinal) &&
                    msg.TryGetProperty("content", out var cEl) &&
                    cEl.ValueKind == JsonValueKind.String)
                {
                    return cEl.GetString();
                }
            }
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static IReadOnlyList<ParamRow> ExtractParams(string? body, TraceRecord record)
    {
        var model = record.Config.Model;
        var stream = "true（include_usage）";
        var maxName = "max_tokens";
        var maxValue = record.Estimate is { } est ? est.MaxTokens.ToString(CultureInfo.InvariantCulture) : "—";
        var effort = !string.IsNullOrEmpty(record.Config.ReasoningEffort) ? record.Config.ReasoningEffort : "不设，用服务默认值";
        var responseFormat = "不设，用服务默认值";

        if (!string.IsNullOrEmpty(body))
        {
            try
            {
                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;
                if (root.ValueKind == JsonValueKind.Object)
                {
                    if (root.TryGetProperty("model", out var mEl) && mEl.ValueKind == JsonValueKind.String)
                        model = mEl.GetString() ?? model;
                    if (root.TryGetProperty("max_tokens", out var mtEl) && mtEl.TryGetInt32(out var mt))
                    {
                        maxName = "max_tokens";
                        maxValue = mt.ToString(CultureInfo.InvariantCulture);
                    }
                    else if (root.TryGetProperty("max_completion_tokens", out var mctEl) && mctEl.TryGetInt32(out var mct))
                    {
                        maxName = "max_completion_tokens";
                        maxValue = mct.ToString(CultureInfo.InvariantCulture);
                    }
                    if (root.TryGetProperty("reasoning_effort", out var reEl) && reEl.ValueKind == JsonValueKind.String)
                        effort = reEl.GetString() ?? effort;
                    if (root.TryGetProperty("response_format", out var rfEl) &&
                        rfEl.ValueKind == JsonValueKind.Object &&
                        rfEl.TryGetProperty("type", out var typeEl) &&
                        typeEl.ValueKind == JsonValueKind.String)
                    {
                        responseFormat = typeEl.GetString() ?? responseFormat;
                    }
                }
            }
            catch (JsonException)
            {
                // Keep defaults.
            }
        }

        return
        [
            new("model", model),
            new("stream", stream),
            new(maxName, maxValue),
            new("reasoning_effort", effort),
            new("response_format", responseFormat),
            new("temperature / top_p", "不设，用服务默认值")
        ];
    }
}
