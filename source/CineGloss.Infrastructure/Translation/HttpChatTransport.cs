using System.Buffers;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Tracing;

namespace CineGloss.Infrastructure.Translation;

public sealed record HttpChatTransportOptions(TimeSpan IdleTimeout, long MaxResponseBytes, string UserAgent)
{
    public static HttpChatTransportOptions Default { get; } = new(
        TimeSpan.FromSeconds(90),
        32L * 1024 * 1024,
        $"CineGloss/{Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.0"}");
}

public sealed class HttpChatTransport : IChatTransport, IModelCatalog, IDisposable
{
    private const int ErrorBodyPrefixLimit = 4096;

    private readonly HttpClient client;
    private readonly ISecretStore secrets;
    private readonly HttpChatTransportOptions options;

    public HttpChatTransport(HttpMessageHandler handler, ISecretStore secrets, HttpChatTransportOptions options)
    {
        ArgumentNullException.ThrowIfNull(handler);
        this.secrets = secrets ?? throw new ArgumentNullException(nameof(secrets));
        this.options = options ?? throw new ArgumentNullException(nameof(options));
        client = new HttpClient(handler, disposeHandler: true)
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
    }

    public static HttpMessageHandler CreateHandler() =>
        new SocketsHttpHandler
        {
            ConnectTimeout = TimeSpan.FromSeconds(30),
            AutomaticDecompression = DecompressionMethods.All
        };

    public async IAsyncEnumerable<ChatStreamUpdate> StreamAsync(
        ChatRequest request,
        [EnumeratorCancellation] CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        var apiKey = secrets.Read(TranslationSecrets.ApiKey);
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new ChatTransportException(ChatErrorKind.MissingKey, null, null);

        var endpoint = BuildEndpoint(request.Profile.BaseUrl);
        var payload = BuildPayload(request);

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new ByteArrayContent(payload)
        };
        httpRequest.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        httpRequest.Headers.TryAddWithoutValidation("User-Agent", options.UserAgent);

        var trace = request.Trace;
        if (trace is not null)
        {
            trace.RequestSent(
                "POST",
                TraceRedaction.Url(endpoint),
                [
                    new TraceHeader("Content-Type", "application/json"),
                    new TraceHeader("Accept", "text/event-stream"),
                    new TraceHeader("User-Agent", options.UserAgent)
                ],
                Encoding.UTF8.GetString(payload));
        }

        using var idleCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        idleCts.CancelAfter(options.IdleTimeout);

        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, idleCts.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested && idleCts.IsCancellationRequested)
        {
            throw new ChatTransportException(ChatErrorKind.Timeout, null, null);
        }
        catch (HttpRequestException)
        {
            throw new ChatTransportException(ChatErrorKind.Network, null, null);
        }
        catch (IOException) when (!ct.IsCancellationRequested)
        {
            throw new ChatTransportException(ChatErrorKind.Network, null, null);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                if (trace is not null)
                    trace.ResponseStarted((int)response.StatusCode, CollectErrorHeaders(response));

                var prefix = await ReadErrorPrefixAsync(response.Content, idleCts.Token, ct, idleCts)
                    .ConfigureAwait(false);
                trace?.ErrorBody(prefix);
                throw ChatErrorClassifier.FromResponse(response.StatusCode, response.Headers, prefix);
            }

            trace?.ResponseStarted((int)response.StatusCode, []);

            idleCts.CancelAfter(options.IdleTimeout);

            Stream stream;
            try
            {
                stream = await response.Content.ReadAsStreamAsync(idleCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested && idleCts.IsCancellationRequested)
            {
                throw new ChatTransportException(ChatErrorKind.Timeout, null, null);
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException && !ct.IsCancellationRequested)
            {
                throw new ChatTransportException(ChatErrorKind.Network, null, null);
            }

            await using (stream.ConfigureAwait(false))
            {
                long totalBytes = 0;
                string? rawFinishReason = null;
                ChatUsage? usage = null;

                var events = SseReader.ReadEventsAsync(stream, bytes =>
                {
                    totalBytes += bytes;
                    if (totalBytes > options.MaxResponseBytes)
                        throw new ChatTransportException(ChatErrorKind.ResponseTooLarge, null, null);
                    idleCts.CancelAfter(options.IdleTimeout);
                }, idleCts.Token);

                var enumerator = events.GetAsyncEnumerator(idleCts.Token);
                await using (enumerator.ConfigureAwait(false))
                {
                    while (true)
                    {
                        bool moved;
                        try
                        {
                            moved = await enumerator.MoveNextAsync().ConfigureAwait(false);
                        }
                        catch (OperationCanceledException) when (!ct.IsCancellationRequested && idleCts.IsCancellationRequested)
                        {
                            throw new ChatTransportException(ChatErrorKind.Timeout, null, null);
                        }
                        catch (ChatTransportException)
                        {
                            throw;
                        }
                        catch (Exception ex) when (ex is HttpRequestException or IOException && !ct.IsCancellationRequested)
                        {
                            throw new ChatTransportException(ChatErrorKind.Network, null, null);
                        }

                        if (!moved)
                            break;

                        trace?.StreamEvent(enumerator.Current);

                        var updates = ParseEvent(enumerator.Current, ref rawFinishReason, ref usage);
                        foreach (var update in updates)
                            yield return update;
                    }
                }

                if (rawFinishReason is null)
                    throw new ChatTransportException(ChatErrorKind.InvalidStream, null, null);

                yield return new ChatStreamUpdate.Completed(MapFinish(rawFinishReason), rawFinishReason, usage);
            }
        }
    }

    public async Task<IReadOnlyList<string>> ListModelsAsync(ModelProfile profile, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(profile);

        var apiKey = secrets.Read(TranslationSecrets.ApiKey);
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new ChatTransportException(ChatErrorKind.MissingKey, null, null);

        using var httpRequest = new HttpRequestMessage(HttpMethod.Get, BuildModelsEndpoint(profile.BaseUrl));
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        httpRequest.Headers.TryAddWithoutValidation("User-Agent", options.UserAgent);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(httpRequest, HttpCompletionOption.ResponseContentRead, timeout.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ChatTransportException(ChatErrorKind.Timeout, null, null);
        }
        catch (HttpRequestException)
        {
            throw new ChatTransportException(ChatErrorKind.Network, null, null);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var prefix = await ReadErrorPrefixAsync(response.Content, timeout.Token, ct, timeout).ConfigureAwait(false);
                throw ChatErrorClassifier.FromResponse(response.StatusCode, response.Headers, prefix);
            }

            var body = await response.Content.ReadAsByteArrayAsync(timeout.Token).ConfigureAwait(false);
            return ParseModelIds(body);
        }
    }

    internal static IReadOnlyList<string> ParseModelIds(ReadOnlySpan<byte> body)
    {
        var ids = new SortedSet<string>(StringComparer.Ordinal);
        try
        {
            var reader = new Utf8JsonReader(body);
            using var doc = JsonDocument.ParseValue(ref reader);
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty("data", out var data) &&
                data.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in data.EnumerateArray())
                {
                    if (entry.ValueKind == JsonValueKind.Object &&
                        entry.TryGetProperty("id", out var id) &&
                        id.ValueKind == JsonValueKind.String &&
                        id.GetString() is { Length: > 0 } value)
                    {
                        ids.Add(value);
                    }
                }
            }
        }
        catch (JsonException)
        {
            throw new ChatTransportException(ChatErrorKind.InvalidStream, null, null);
        }
        return ids.ToArray();
    }

    public void Dispose() => client.Dispose();

    private static IReadOnlyList<TraceHeader> CollectErrorHeaders(HttpResponseMessage response)
    {
        var headers = new List<TraceHeader>(3);
        if (response.Content.Headers.TryGetValues("Content-Type", out var contentType))
            headers.Add(new TraceHeader("Content-Type", string.Join(", ", contentType)));
        if (response.Headers.TryGetValues("Retry-After", out var retryAfter))
            headers.Add(new TraceHeader("Retry-After", string.Join(", ", retryAfter)));
        if (response.Headers.TryGetValues("retry-after-ms", out var retryAfterMs))
            headers.Add(new TraceHeader("retry-after-ms", string.Join(", ", retryAfterMs)));
        return headers;
    }

    private static string BuildModelsEndpoint(Uri baseUrl)
    {
        var trimmed = baseUrl.ToString().TrimEnd('/');
        if (trimmed.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
            trimmed = trimmed[..^"/chat/completions".Length];
        return trimmed + "/models";
    }

    private static string BuildEndpoint(Uri baseUrl)
    {
        var trimmed = baseUrl.ToString().TrimEnd('/');
        return trimmed.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)
            ? trimmed
            : trimmed + "/chat/completions";
    }

    private static byte[] BuildPayload(ChatRequest request)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("model", request.Profile.Model);

            writer.WriteStartArray("messages");
            writer.WriteStartObject();
            writer.WriteString("role", "system");
            writer.WriteString("content", request.SystemPrompt);
            writer.WriteEndObject();
            writer.WriteStartObject();
            writer.WriteString("role", "user");
            writer.WriteString("content", request.UserContent);
            writer.WriteEndObject();
            writer.WriteEndArray();

            writer.WriteBoolean("stream", true);

            writer.WriteStartObject("stream_options");
            writer.WriteBoolean("include_usage", true);
            writer.WriteEndObject();

            if (request.Profile.Provider == ChatProvider.DeepSeek)
                writer.WriteNumber("max_tokens", request.MaxTokens);
            else
                writer.WriteNumber("max_completion_tokens", request.MaxTokens);

            if (!string.IsNullOrEmpty(request.Profile.ReasoningEffort))
                writer.WriteString("reasoning_effort", request.Profile.ReasoningEffort);

            if (request.JsonObject && request.Profile.Provider == ChatProvider.DeepSeek)
            {
                writer.WriteStartObject("response_format");
                writer.WriteString("type", "json_object");
                writer.WriteEndObject();
            }

            writer.WriteEndObject();
        }

        return buffer.WrittenSpan.ToArray();
    }

    private static async Task<string> ReadErrorPrefixAsync(
        HttpContent content,
        CancellationToken linkedToken,
        CancellationToken callerToken,
        CancellationTokenSource idleCts)
    {
        try
        {
            await using var stream = await content.ReadAsStreamAsync(linkedToken).ConfigureAwait(false);
            var buffer = new byte[ErrorBodyPrefixLimit];
            var total = 0;
            while (total < buffer.Length)
            {
                var read = await stream.ReadAsync(buffer.AsMemory(total), linkedToken).ConfigureAwait(false);
                if (read == 0)
                    break;
                total += read;
            }
            return Encoding.UTF8.GetString(buffer, 0, total);
        }
        catch (OperationCanceledException) when (!callerToken.IsCancellationRequested && idleCts.IsCancellationRequested)
        {
            throw new ChatTransportException(ChatErrorKind.Timeout, null, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            return string.Empty;
        }
    }

    private static List<ChatStreamUpdate> ParseEvent(
        string json,
        ref string? rawFinishReason,
        ref ChatUsage? usage)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            throw new ChatTransportException(ChatErrorKind.InvalidStream, null, null);
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new ChatTransportException(ChatErrorKind.InvalidStream, null, null);

            if (root.TryGetProperty("error", out var err) && err.ValueKind != JsonValueKind.Null)
                throw ChatErrorClassifier.FromMidstreamError(err);

            var updates = new List<ChatStreamUpdate>(2);
            var hasTopUsage = false;
            if (root.TryGetProperty("usage", out var topUsage) && topUsage.ValueKind == JsonValueKind.Object)
            {
                usage = ParseUsage(topUsage);
                hasTopUsage = true;
            }

            if (root.TryGetProperty("choices", out var choices) &&
                choices.ValueKind == JsonValueKind.Array &&
                choices.GetArrayLength() > 0)
            {
                var choice = choices[0];
                if (choice.ValueKind == JsonValueKind.Object)
                {
                    if (!hasTopUsage &&
                        choice.TryGetProperty("usage", out var choiceUsage) &&
                        choiceUsage.ValueKind == JsonValueKind.Object)
                    {
                        usage = ParseUsage(choiceUsage);
                    }

                    if (choice.TryGetProperty("delta", out var delta) && delta.ValueKind == JsonValueKind.Object)
                    {
                        var reasoning = FirstNonEmptyString(delta, "reasoning_content", "reasoning", "reasoning_text");
                        if (reasoning is not null)
                            updates.Add(new ChatStreamUpdate.Reasoning(reasoning.Length));

                        if (delta.TryGetProperty("content", out var contentEl) &&
                            contentEl.ValueKind == JsonValueKind.String)
                        {
                            var text = contentEl.GetString();
                            if (!string.IsNullOrEmpty(text))
                                updates.Add(new ChatStreamUpdate.Content(text));
                        }
                    }

                    if (choice.TryGetProperty("finish_reason", out var finishEl) &&
                        finishEl.ValueKind == JsonValueKind.String)
                    {
                        var reason = finishEl.GetString();
                        if (!string.IsNullOrEmpty(reason))
                            rawFinishReason = reason;
                    }
                }
            }

            return updates;
        }
    }

    private static string? FirstNonEmptyString(JsonElement obj, params string[] names)
    {
        foreach (var name in names)
        {
            if (obj.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String)
            {
                var text = el.GetString();
                if (!string.IsNullOrEmpty(text))
                    return text;
            }
        }
        return null;
    }

    private static ChatUsage ParseUsage(JsonElement obj)
    {
        var prompt = TryGetInt(obj, "prompt_tokens") ?? 0;
        var completion = TryGetInt(obj, "completion_tokens") ?? 0;

        int? reasoning = null;
        if (obj.TryGetProperty("completion_tokens_details", out var compDetails) &&
            compDetails.ValueKind == JsonValueKind.Object)
        {
            reasoning = TryGetInt(compDetails, "reasoning_tokens");
        }
        reasoning ??= TryGetInt(obj, "reasoning_tokens");

        int? cacheHit = TryGetInt(obj, "prompt_cache_hit_tokens");
        if (cacheHit is null &&
            obj.TryGetProperty("prompt_tokens_details", out var promptDetails) &&
            promptDetails.ValueKind == JsonValueKind.Object)
        {
            cacheHit = TryGetInt(promptDetails, "cached_tokens");
        }
        cacheHit ??= TryGetInt(obj, "cached_tokens");

        var cacheMiss = TryGetInt(obj, "prompt_cache_miss_tokens");

        return new ChatUsage(prompt, completion, reasoning, cacheHit, cacheMiss);
    }

    private static int? TryGetInt(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var value)
            ? value
            : null;

    private static ChatFinish MapFinish(string reason) => reason switch
    {
        "stop" => ChatFinish.Stop,
        "length" => ChatFinish.Length,
        "content_filter" => ChatFinish.ContentFilter,
        "tool_calls" or "function_call" => ChatFinish.ToolCalls,
        "insufficient_system_resource" => ChatFinish.InsufficientResource,
        "aborted" => ChatFinish.Aborted,
        _ => ChatFinish.Unknown
    };
}
