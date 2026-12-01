using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using CineGloss.Core.Translation.Tracing;

namespace CineGloss.Presentation.Player.Translation.Trace;

public static class RawText
{
    private const int SystemPreviewChars = 200;

    private static readonly JsonWriterOptions IndentedOptions = new()
    {
        Indented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static IReadOnlyList<CodeLine> Request(TraceRecord record, bool expandUser)
    {
        ArgumentNullException.ThrowIfNull(record);
        var lines = new List<CodeLine>();
        var req = record.Request;
        if (req is null)
        {
            lines.Add(new CodeLine([new CodeSpan("// 没有记录到发出的请求", CodeKind.Comment)]));
            return lines;
        }

        lines.Add(new CodeLine([new CodeSpan($"{req.Method} {req.Url}", CodeKind.Header)]));
        foreach (var h in req.Headers)
            lines.Add(new CodeLine([new CodeSpan($"{h.Name}: {h.Value}", CodeKind.Header)]));
        lines.Add(new CodeLine([
            new CodeSpan("Authorization: Bearer ", CodeKind.Header),
            new CodeSpan("sk-••••（记录里不保存）", CodeKind.Redacted)
        ]));
        lines.Add(new CodeLine([]));

        var formatted = FormatRequestBody(req.Body, expandUser, out var isJson);
        foreach (var line in SplitLines(formatted))
            lines.Add(isJson ? JsonHighlighter.Line(line) : new CodeLine([new CodeSpan(line, CodeKind.Plain)]));

        return lines;
    }

    public static IReadOnlyList<CodeLine> Response(TraceRecord record, bool stream)
    {
        ArgumentNullException.ThrowIfNull(record);
        var lines = new List<CodeLine>();
        var resp = record.Response;
        if (resp is null)
        {
            lines.Add(new CodeLine([new CodeSpan("// 没有收到响应", CodeKind.Comment)]));
            return lines;
        }

        if (resp.Status is { } st && st >= 400)
        {
            lines.Add(new CodeLine([new CodeSpan(string.Create(CultureInfo.InvariantCulture, $"HTTP {st}"), CodeKind.Header)]));
            foreach (var h in resp.ErrorHeaders)
                lines.Add(new CodeLine([new CodeSpan($"{h.Name}: {h.Value}", CodeKind.Header)]));
            lines.Add(new CodeLine([]));

            var prefix = resp.ErrorBodyPrefix ?? "";
            if (TryPrettyJson(prefix, out var prettyErr))
            {
                foreach (var line in SplitLines(prettyErr))
                    lines.Add(JsonHighlighter.Line(line));
            }
            else if (!string.IsNullOrEmpty(prefix))
            {
                foreach (var line in SplitLines(prefix))
                    lines.Add(new CodeLine([new CodeSpan(line, CodeKind.Plain)]));
            }
            return lines;
        }

        if (stream)
        {
            if (resp.Events.Count == 0)
            {
                lines.Add(new CodeLine([new CodeSpan("// 没有收到流式事件", CodeKind.Comment)]));
                return lines;
            }

            foreach (var ev in resp.Events)
            {
                var timePrefix = string.Create(CultureInfo.InvariantCulture, $"+{ev.Ms / 1000.0:0.00}s ");
                var spans = new List<CodeSpan>
                {
                    new(timePrefix, CodeKind.Time),
                    new("data: ", CodeKind.Plain)
                };
                spans.AddRange(JsonHighlighter.Line(ev.Data).Spans);
                lines.Add(new CodeLine(spans));
            }
            return lines;
        }

        if (TryPrettyJson(resp.Content, out var pretty))
        {
            lines.Add(new CodeLine([new CodeSpan("// 把流里各段 content 拼起来，就是模型输出的完整 JSON", CodeKind.Comment)]));
            foreach (var line in SplitLines(pretty))
                lines.Add(JsonHighlighter.Line(line));
        }
        else
        {
            lines.Add(new CodeLine([new CodeSpan("// 不是完整的 JSON，原样显示", CodeKind.Comment)]));
            if (!string.IsNullOrEmpty(resp.Content))
            {
                foreach (var line in SplitLines(resp.Content))
                    lines.Add(new CodeLine([new CodeSpan(line, CodeKind.Plain)]));
            }
        }
        return lines;
    }

    public static string CopyRequest(TraceRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return record.Request?.Body ?? "";
    }

    public static string CopyResponse(TraceRecord record, bool stream)
    {
        ArgumentNullException.ThrowIfNull(record);
        var resp = record.Response;
        if (resp is null)
            return "";

        if (resp.Status is >= 400)
            return resp.ErrorBodyPrefix ?? "";

        if (stream)
            return string.Join("\n\n", resp.Events.Select(e => $"data: {e.Data}"));

        return TryPrettyJson(resp.Content, out var pretty) ? pretty : resp.Content;
    }

    private static string FormatRequestBody(string body, bool expandUser, out bool isJson)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            isJson = false;
            return "";
        }

        try
        {
            using var doc = JsonDocument.Parse(body);
            var buffer = new ArrayBufferWriter<byte>();
            using (var writer = new Utf8JsonWriter(buffer, IndentedOptions))
            {
                WriteRequestElement(writer, doc.RootElement, expandUser, isRoot: true);
            }
            isJson = true;
            return Encoding.UTF8.GetString(buffer.WrittenSpan);
        }
        catch (JsonException)
        {
            isJson = false;
            return body;
        }
    }

    private static void WriteRequestElement(Utf8JsonWriter writer, JsonElement element, bool expandUser, bool isRoot)
    {
        if (isRoot && element.ValueKind == JsonValueKind.Object)
        {
            writer.WriteStartObject();
            foreach (var prop in element.EnumerateObject())
            {
                writer.WritePropertyName(prop.Name);
                if (prop.Name == "messages" && prop.Value.ValueKind == JsonValueKind.Array)
                {
                    writer.WriteStartArray();
                    foreach (var msg in prop.Value.EnumerateArray())
                        WriteMessage(writer, msg, expandUser);
                    writer.WriteEndArray();
                }
                else
                {
                    prop.Value.WriteTo(writer);
                }
            }
            writer.WriteEndObject();
            return;
        }
        element.WriteTo(writer);
    }

    private static void WriteMessage(Utf8JsonWriter writer, JsonElement msg, bool expandUser)
    {
        if (msg.ValueKind != JsonValueKind.Object)
        {
            msg.WriteTo(writer);
            return;
        }

        var role = msg.TryGetProperty("role", out var rEl) && rEl.ValueKind == JsonValueKind.String ? rEl.GetString() : null;
        writer.WriteStartObject();
        foreach (var prop in msg.EnumerateObject())
        {
            writer.WritePropertyName(prop.Name);
            if (prop.Name == "content" && prop.Value.ValueKind == JsonValueKind.String)
            {
                var content = prop.Value.GetString() ?? "";
                if (role == "system" && content.Length > SystemPreviewChars)
                {
                    var preview = string.Create(
                        CultureInfo.InvariantCulture,
                        $"{content[..SystemPreviewChars]}……（系统规则全文 {content.Length} 字符，见“原文与译文”页）");
                    writer.WriteStringValue(preview);
                    continue;
                }
                if (role == "user" && expandUser)
                {
                    try
                    {
                        using var nested = JsonDocument.Parse(content);
                        nested.RootElement.WriteTo(writer);
                        continue;
                    }
                    catch (JsonException)
                    {
                        // Fall through to write string as-is.
                    }
                }
            }
            prop.Value.WriteTo(writer);
        }
        writer.WriteEndObject();
    }

    private static bool TryPrettyJson(string text, out string formatted)
    {
        formatted = "";
        if (string.IsNullOrWhiteSpace(text))
            return false;
        try
        {
            using var doc = JsonDocument.Parse(text);
            var buffer = new ArrayBufferWriter<byte>();
            using (var writer = new Utf8JsonWriter(buffer, IndentedOptions))
                doc.RootElement.WriteTo(writer);
            formatted = Encoding.UTF8.GetString(buffer.WrittenSpan);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string[] SplitLines(string text) =>
        text.ReplaceLineEndings("\n").Split('\n');
}
