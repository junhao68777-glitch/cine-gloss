#:sdk Microsoft.NET.Sdk.Web
#:property TargetFramework=net10.0
#:property Nullable=enable
#:property ImplicitUsings=enable
#:property PublishAot=false

using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

var port = 8099;
var defaultBatchSeconds = 5.0;
string? logPath = null;
string? controlPath = null;
string? reportPath = null;
DateTimeOffset? reportFrom = null;
DateTimeOffset? reportTo = null;

for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--port" when i + 1 < args.Length && int.TryParse(args[++i], out var p):
            port = p;
            break;
        case "--batch-seconds" when i + 1 < args.Length && double.TryParse(args[++i], CultureInfo.InvariantCulture, out var bs):
            defaultBatchSeconds = Math.Max(0.1, bs);
            break;
        case "--log" when i + 1 < args.Length:
            logPath = Path.GetFullPath(args[++i]);
            break;
        case "--control" when i + 1 < args.Length:
            controlPath = Path.GetFullPath(args[++i]);
            break;
        case "--report" when i + 1 < args.Length:
            reportPath = Path.GetFullPath(args[++i]);
            break;
        case "--from" when i + 1 < args.Length && DateTimeOffset.TryParse(args[++i], CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var rf):
            reportFrom = rf;
            break;
        case "--to" when i + 1 < args.Length && DateTimeOffset.TryParse(args[++i], CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var rt):
            reportTo = rt;
            break;
    }
}

if (reportPath is not null)
{
    PrintReport(reportPath, reportFrom, reportTo);
    return;
}

if (logPath is not null)
    Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);

var logLock = new object();
long nextReqId = 0;
var jsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

ControlConfig ReadControl()
{
    if (string.IsNullOrEmpty(controlPath) || !File.Exists(controlPath))
        return new ControlConfig(defaultBatchSeconds, "ok");
    try
    {
        using var fs = new FileStream(controlPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var parsed = JsonSerializer.Deserialize<ControlConfig>(fs, jsonOpts);
        return parsed is null
            ? new ControlConfig(defaultBatchSeconds, "ok")
            : new ControlConfig(parsed.BatchSeconds > 0 ? parsed.BatchSeconds : defaultBatchSeconds, parsed.Mode ?? "ok");
    }
    catch
    {
        return new ControlConfig(defaultBatchSeconds, "ok");
    }
}

void WriteLog(LogEntry entry)
{
    if (logPath is null)
        return;
    var line = JsonSerializer.Serialize(entry) + Environment.NewLine;
    lock (logLock)
        File.AppendAllText(logPath, line, Encoding.UTF8);
}

var builder = WebApplication.CreateSlimBuilder();
builder.Logging.ClearProviders();
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(port);
});

var app = builder.Build();

app.MapGet("/v1/models", HandleModels);
app.MapGet("/models", HandleModels);
app.MapPost("/v1/chat/completions", HandleChatAsync);
app.MapPost("/chat/completions", HandleChatAsync);

Console.WriteLine($"slow-chat listening 0.0.0.0:{port} batchSeconds={defaultBatchSeconds.ToString(CultureInfo.InvariantCulture)} log={logPath ?? "none"} control={controlPath ?? "none"}");
await app.RunAsync();

IResult HandleModels() => Results.Json(new
{
    @object = "list",
    data = new[]
    {
        new { id = "slow-chat", @object = "model" },
        new { id = "slow-chat-2", @object = "model" }
    }
});

async Task HandleChatAsync(HttpContext ctx)
{
    var id = Interlocked.Increment(ref nextReqId);
    var arrivedAt = DateTimeOffset.UtcNow;
    var control = ReadControl();
    var bodyText = string.Empty;
    using (var reader = new StreamReader(ctx.Request.Body, Encoding.UTF8))
        bodyText = await reader.ReadToEndAsync(ctx.RequestAborted);

    var reqKind = "other";
    var itemCount = 0;
    string payloadJson = "OK";
    var stream = false;

    try
    {
        using var reqDoc = JsonDocument.Parse(bodyText);
        if (reqDoc.RootElement.TryGetProperty("stream", out var streamEl) && streamEl.ValueKind == JsonValueKind.True)
            stream = true;

        var userContent = ExtractLastUserContent(reqDoc.RootElement);
        if (TryParseObject(userContent, out var userDoc))
        {
            using (userDoc)
            {
                var root = userDoc.RootElement;
                if (root.TryGetProperty("items", out var itemsEl) && itemsEl.ValueKind == JsonValueKind.Array)
                {
                    reqKind = "batch";
                    itemCount = itemsEl.GetArrayLength();
                    var withReference = root.TryGetProperty("reference", out _);
                    payloadJson = BuildTranslationPayload(itemsEl, withReference);
                }
                else if (root.TryGetProperty("title", out var titleEl) && titleEl.ValueKind == JsonValueKind.String)
                {
                    reqKind = "context";
                    var title = titleEl.GetString() ?? "Show";
                    payloadJson = BuildContextPayload(title);
                }
            }
        }
    }
    catch
    {
        // Keep default response if request body is malformed.
    }

    if (string.Equals(control.Mode, "http500", StringComparison.OrdinalIgnoreCase))
    {
        ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
        ctx.Response.ContentType = "application/json";
        await ctx.Response.WriteAsync("""{"error":{"message":"injected http500","type":"server_error"}}""");
        var ended = DateTimeOffset.UtcNow;
        WriteLog(new LogEntry(id, reqKind, itemCount, arrivedAt, ended, "http500"));
        Console.WriteLine($"req={id} kind={reqKind} items={itemCount} outcome=http500");
        return;
    }

    if (string.Equals(control.Mode, "http401", StringComparison.OrdinalIgnoreCase))
    {
        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
        ctx.Response.ContentType = "application/json";
        await ctx.Response.WriteAsync("""{"error":{"message":"injected http401","type":"authentication_error"}}""");
        var ended = DateTimeOffset.UtcNow;
        WriteLog(new LogEntry(id, reqKind, itemCount, arrivedAt, ended, "http401"));
        Console.WriteLine($"req={id} kind={reqKind} items={itemCount} outcome=http401");
        return;
    }

    if (string.Equals(control.Mode, "http402", StringComparison.OrdinalIgnoreCase))
    {
        ctx.Response.StatusCode = StatusCodes.Status402PaymentRequired;
        ctx.Response.ContentType = "application/json";
        await ctx.Response.WriteAsync("""{"error":{"message":"injected http402","type":"insufficient_quota"}}""");
        var ended = DateTimeOffset.UtcNow;
        WriteLog(new LogEntry(id, reqKind, itemCount, arrivedAt, ended, "http402"));
        Console.WriteLine($"req={id} kind={reqKind} items={itemCount} outcome=http402");
        return;
    }

    if (!stream)
    {
        ctx.Response.StatusCode = StatusCodes.Status200OK;
        ctx.Response.ContentType = "application/json";
        var response = JsonSerializer.Serialize(new
        {
            id = $"chatcmpl-{id}",
            @object = "chat.completion",
            model = "slow-chat",
            choices = new[]
            {
                new
                {
                    index = 0,
                    message = new { role = "assistant", content = payloadJson },
                    finish_reason = "stop"
                }
            },
            usage = new { prompt_tokens = 20, completion_tokens = 15, total_tokens = 35 }
        });
        await ctx.Response.WriteAsync(response, ctx.RequestAborted);
        var ended = DateTimeOffset.UtcNow;
        WriteLog(new LogEntry(id, reqKind, itemCount, arrivedAt, ended, "ok"));
        Console.WriteLine($"req={id} kind={reqKind} items={itemCount} outcome=ok");
        return;
    }

    ctx.Response.StatusCode = StatusCodes.Status200OK;
    ctx.Response.ContentType = "text/event-stream";
    ctx.Response.Headers.CacheControl = "no-cache";
    ctx.Response.Headers.Connection = "keep-alive";

    var outcome = "ok";
    try
    {
        var durationSeconds = reqKind == "batch" ? control.BatchSeconds : Math.Min(control.BatchSeconds, 1.0);
        var contentToSend = string.Equals(control.Mode, "truncate", StringComparison.OrdinalIgnoreCase) && payloadJson.Length > 10
            ? payloadJson[..(payloadJson.Length / 2)]
            : payloadJson;

        var chunkSize = reqKind == "batch" ? Math.Max(1, Math.Min(24, contentToSend.Length)) : contentToSend.Length;
        var chunks = SplitChunks(contentToSend, Math.Max(1, chunkSize));
        var steps = Math.Max(1, chunks.Count);
        var delayMs = durationSeconds * 1000.0 / steps;
        var maxChunkDelayMs = 20_000.0;

        for (var i = 0; i < chunks.Count; i++)
        {
            if (reqKind == "batch" && durationSeconds > 0)
            {
                var remainingMs = delayMs;
                while (remainingMs > 0)
                {
                    var waitMs = Math.Min(remainingMs, maxChunkDelayMs);
                    await Task.Delay(TimeSpan.FromMilliseconds(waitMs), ctx.RequestAborted);
                    remainingMs -= waitMs;
                    if (remainingMs > 0)
                    {
                        await ctx.Response.WriteAsync(": keepalive\n\n", ctx.RequestAborted);
                        await ctx.Response.Body.FlushAsync(ctx.RequestAborted);
                    }
                }
            }

            var sse = JsonSerializer.Serialize(new
            {
                id = $"chatcmpl-{id}",
                @object = "chat.completion.chunk",
                model = "slow-chat",
                choices = new[]
                {
                    new { index = 0, delta = new { content = chunks[i] }, finish_reason = (string?)null }
                }
            });
            await ctx.Response.WriteAsync($"data: {sse}\n\n", ctx.RequestAborted);
            await ctx.Response.Body.FlushAsync(ctx.RequestAborted);
        }

        if (string.Equals(control.Mode, "truncate", StringComparison.OrdinalIgnoreCase))
        {
            outcome = "truncate";
        }
        else
        {
            var finalSse = JsonSerializer.Serialize(new
            {
                id = $"chatcmpl-{id}",
                @object = "chat.completion.chunk",
                model = "slow-chat",
                choices = new[]
                {
                    new { index = 0, delta = new { }, finish_reason = "stop" }
                },
                usage = new
                {
                    prompt_tokens = Math.Max(20, itemCount * 15),
                    completion_tokens = Math.Max(10, itemCount * 12),
                    total_tokens = Math.Max(30, itemCount * 27)
                }
            });
            await ctx.Response.WriteAsync($"data: {finalSse}\n\n", ctx.RequestAborted);
            await ctx.Response.WriteAsync("data: [DONE]\n\n", ctx.RequestAborted);
            await ctx.Response.Body.FlushAsync(ctx.RequestAborted);
        }
    }
    catch (OperationCanceledException)
    {
        outcome = "disconnected";
    }
    catch (IOException)
    {
        outcome = "disconnected";
    }
    finally
    {
        var ended = DateTimeOffset.UtcNow;
        WriteLog(new LogEntry(id, reqKind, itemCount, arrivedAt, ended, outcome));
        Console.WriteLine($"req={id} kind={reqKind} items={itemCount} outcome={outcome} ms={(ended - arrivedAt).TotalMilliseconds:F0}");
    }
}

static string ExtractLastUserContent(JsonElement root)
{
    if (!root.TryGetProperty("messages", out var messages) || messages.ValueKind != JsonValueKind.Array)
        return string.Empty;
    var last = string.Empty;
    foreach (var msg in messages.EnumerateArray())
    {
        if (msg.TryGetProperty("role", out var role) && role.GetString() == "user" &&
            msg.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String)
        {
            last = content.GetString() ?? string.Empty;
        }
    }
    return last;
}

static bool TryParseObject(string text, out JsonDocument doc)
{
    doc = null!;
    if (string.IsNullOrWhiteSpace(text))
        return false;
    try
    {
        doc = JsonDocument.Parse(text);
        if (doc.RootElement.ValueKind == JsonValueKind.Object)
            return true;
        doc.Dispose();
        return false;
    }
    catch
    {
        return false;
    }
}

static string BuildTranslationPayload(JsonElement itemsEl, bool withReference)
{
    using var stream = new MemoryStream();
    using (var writer = new Utf8JsonWriter(stream))
    {
        writer.WriteStartObject();
        writer.WriteStartArray("items");
        foreach (var item in itemsEl.EnumerateArray())
        {
            var cueId = item.TryGetProperty("id", out var idEl) && idEl.TryGetInt32(out var parsedId) ? parsedId : 0;
            var text = item.TryGetProperty("text", out var textEl) ? textEl.GetString() ?? string.Empty : string.Empty;
            var translation = MirrorStructure(text, cueId);
            var glossWord = PickWord(text);

            writer.WriteStartObject();
            writer.WriteNumber("id", cueId);
            if (withReference)
                writer.WriteString("source", "own");
            writer.WriteString("translation", translation);
            writer.WriteStartArray("glosses");
            if (glossWord is not null)
            {
                writer.WriteStartObject();
                writer.WriteString("term", glossWord);
                writer.WriteString("meaning", "示例释义");
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
    }
    return Encoding.UTF8.GetString(stream.ToArray());
}

static string MirrorStructure(string source, int cueId)
{
    var normalized = source.ReplaceLineEndings("\n");
    var lines = normalized.Split('\n');
    var resultLines = new string[lines.Length];
    for (var i = 0; i < lines.Length; i++)
    {
        var line = lines[i];
        var tokens = Regex.Matches(line, @"</?(?:i|b|u)>|\{\\[ib][01]\}")
            .Select(m => m.Value)
            .ToList();
        var music = string.Concat(Regex.Matches(line, @"[♪♫]").Select(m => m.Value));
        var leader = line.TrimStart().StartsWith('-') ? "- " : string.Empty;
        var core = $"{leader}{music}译文{cueId}-{i + 1}";
        if (tokens.Count == 0)
        {
            resultLines[i] = core;
        }
        else if (tokens.Count == 1)
        {
            var t = tokens[0];
            resultLines[i] = t.StartsWith("</", StringComparison.Ordinal) || t.EndsWith("0}", StringComparison.Ordinal)
                ? $"{core}{t}"
                : $"{t}{core}";
        }
        else
        {
            resultLines[i] = $"{tokens[0]}{core}{string.Concat(tokens.Skip(1))}";
        }
    }
    return string.Join('\n', resultLines);
}

static string? PickWord(string text)
{
    foreach (Match match in Regex.Matches(text, @"[A-Za-z]{4,}"))
    {
        var word = match.Value;
        if (!string.Equals(word, "this", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(word, "that", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(word, "with", StringComparison.OrdinalIgnoreCase))
            return word;
    }
    return null;
}

static string BuildContextPayload(string title) => JsonSerializer.Serialize(new
{
    background = $"《{title}》是一部用于本地测试的剧集。",
    glossary = new[]
    {
        new { source = title, target = title, note = "片名" },
        new { source = "Winterfell", target = "临冬城", note = "地名" }
    }
});

static List<string> SplitChunks(string text, int chunkSize)
{
    var list = new List<string>();
    for (var i = 0; i < text.Length; i += chunkSize)
        list.Add(text.Substring(i, Math.Min(chunkSize, text.Length - i)));
    return list;
}

static void PrintReport(string path, DateTimeOffset? from, DateTimeOffset? to)
{
    if (!File.Exists(path))
    {
        Console.WriteLine($"report: log not found: {path}");
        return;
    }
    var entries = new List<LogEntry>();
    foreach (var line in File.ReadLines(path))
    {
        if (string.IsNullOrWhiteSpace(line))
            continue;
        var entry = JsonSerializer.Deserialize<LogEntry>(line);
        if (entry is null)
            continue;
        if (from is { } f && entry.EndedAt < f)
            continue;
        if (to is { } t && entry.ArrivedAt > t)
            continue;
        entries.Add(entry);
    }

    var arrivedInRange = entries.Count(e => (from is null || e.ArrivedAt >= from) && (to is null || e.ArrivedAt <= to));
    var ok = entries.Count(e => e.Outcome == "ok");
    var disconnected = entries.Count(e => e.Outcome == "disconnected");
    var http500 = entries.Count(e => e.Outcome == "http500");
    var http401 = entries.Count(e => e.Outcome == "http401");
    var http402 = entries.Count(e => e.Outcome == "http402");
    var truncate = entries.Count(e => e.Outcome == "truncate");

    var events = new List<DateTimeOffset>();
    foreach (var e in entries)
    {
        if ((from is null || e.ArrivedAt >= from) && (to is null || e.ArrivedAt <= to))
            events.Add(e.ArrivedAt);
        if ((from is null || e.EndedAt >= from) && (to is null || e.EndedAt <= to))
            events.Add(e.EndedAt);
    }
    events.Sort();
    double maxGapSec = 0;
    for (var i = 1; i < events.Count; i++)
        maxGapSec = Math.Max(maxGapSec, (events[i] - events[i - 1]).TotalSeconds);

    Console.WriteLine($"total={entries.Count} arrived={arrivedInRange} ok={ok} disconnected={disconnected} http500={http500} http401={http401} http402={http402} truncate={truncate} maxGapSec={maxGapSec.ToString("F1", CultureInfo.InvariantCulture)}");
}

sealed record ControlConfig(double BatchSeconds, string Mode);
sealed record LogEntry(long Id, string Kind, int ItemCount, DateTimeOffset ArrivedAt, DateTimeOffset EndedAt, string Outcome);
