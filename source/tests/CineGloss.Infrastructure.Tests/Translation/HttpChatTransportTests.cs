using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Tracing;
using CineGloss.Infrastructure.Translation;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Translation;

public sealed class HttpChatTransportTests
{
    private static ModelProfile DeepSeekProfile(string? effort = "low") =>
        new(ChatProvider.DeepSeek, new Uri("https://api.deepseek.com"), "deepseek-flash", 1_000_000, 393_216, effort);

    private static ModelProfile CompatibleProfile(string baseUrl = "http://localhost:8080/v1/", string? effort = null) =>
        new(ChatProvider.OpenAiCompatible, new Uri(baseUrl), "gpt-local", 128_000, 16_384, effort);

    private static ChatRequest SampleRequest(ModelProfile? profile = null, int maxTokens = 1000, bool jsonObject = true) =>
        new(profile ?? DeepSeekProfile(), "sys", "usr", maxTokens, jsonObject);

    private static string FixturePath(string name) =>
        Path.Combine(AppContext.BaseDirectory, "Translation", "Fixtures", name);

    private static async Task<(string Content, int ReasoningChars, ChatStreamUpdate.Completed Completed)> ReadAllAsync(
        HttpChatTransport transport, ChatRequest request)
    {
        var content = new StringBuilder();
        var reasoning = 0;
        ChatStreamUpdate.Completed? completed = null;
        await foreach (var update in transport.StreamAsync(request, TestContext.Current.CancellationToken))
        {
            switch (update)
            {
                case ChatStreamUpdate.Content c:
                    content.Append(c.Text);
                    break;
                case ChatStreamUpdate.Reasoning r:
                    reasoning += r.Characters;
                    break;
                case ChatStreamUpdate.Completed done:
                    Assert.Null(completed);
                    completed = done;
                    break;
            }
        }

        Assert.NotNull(completed);
        return (content.ToString(), reasoning, completed!);
    }

    private static HttpChatTransport CreateTransport(
        HttpMessageHandler handler,
        string? apiKey = "test-key",
        HttpChatTransportOptions? options = null)
    {
        var secrets = new MemorySecretStore();
        if (apiKey is not null)
            secrets.Write(TranslationSecrets.ApiKey, apiKey);
        return new HttpChatTransport(handler, secrets, options ?? HttpChatTransportOptions.Default);
    }

    [Fact]
    public async Task Basic()
    {
        var handler = ReplayHandler.FromFile(FixturePath("basic.sse"));
        using var transport = CreateTransport(handler);
        var (content, reasoning, completed) = await ReadAllAsync(transport, SampleRequest());

        Assert.Equal("""{"items":[{"id":0,"translation":"你好"}]}""", content);
        Assert.Equal(0, reasoning);
        Assert.Equal(ChatFinish.Stop, completed.Finish);
        Assert.Equal("stop", completed.RawFinishReason);
        Assert.Equal(new ChatUsage(100, 30, 0, 80, 20), completed.Usage);
    }

    [Fact]
    public async Task Reasoning()
    {
        var handler = ReplayHandler.FromFile(FixturePath("reasoning.sse"));
        using var transport = CreateTransport(handler);
        var (content, reasoning, completed) = await ReadAllAsync(transport, SampleRequest());

        Assert.Equal("""{"items":[]}""", content);
        Assert.Equal("step1step2step3step4".Length, reasoning);
        Assert.DoesNotContain("step1", content);
        Assert.Equal(ChatFinish.Stop, completed.Finish);
        Assert.Equal(42, completed.Usage?.ReasoningTokens);
    }

    [Fact]
    public async Task KeepaliveCrlf()
    {
        var handler = ReplayHandler.FromFile(FixturePath("keepalive-crlf.sse"));
        using var transport = CreateTransport(handler);
        var (content, reasoning, completed) = await ReadAllAsync(transport, SampleRequest());

        Assert.Equal("""{"items":[{"id":0,"translation":"你好"}]}""", content);
        Assert.Equal(0, reasoning);
        Assert.Equal(ChatFinish.Stop, completed.Finish);
        Assert.Equal(new ChatUsage(100, 30, 0, 80, 20), completed.Usage);
    }

    [Fact]
    public async Task SplitUtf8()
    {
        var handler = ReplayHandler.FromFile(FixturePath("split-utf8.sse"), oneByteAtATime: true);
        using var transport = CreateTransport(handler);
        var (content, _, completed) = await ReadAllAsync(transport, SampleRequest());

        Assert.Equal("""{"items":[{"id":0,"translation":"中文测试，全角符号！"}]}""", content);
        Assert.DoesNotContain('\uFFFD', content);
        Assert.Equal(ChatFinish.Stop, completed.Finish);
    }

    [Fact]
    public async Task Length()
    {
        var handler = ReplayHandler.FromFile(FixturePath("length.sse"));
        using var transport = CreateTransport(handler);
        var (_, _, completed) = await ReadAllAsync(transport, SampleRequest());

        Assert.Equal(ChatFinish.Length, completed.Finish);
        Assert.Equal("length", completed.RawFinishReason);
    }

    [Fact]
    public async Task NoFinish()
    {
        var handler = ReplayHandler.FromFile(FixturePath("no-finish.sse"));
        using var transport = CreateTransport(handler);
        var ex = await Assert.ThrowsAsync<ChatTransportException>(() => ReadAllAsync(transport, SampleRequest()));
        Assert.Equal(ChatErrorKind.InvalidStream, ex.Kind);
    }

    [Fact]
    public async Task NoDone()
    {
        var handler = ReplayHandler.FromFile(FixturePath("no-done.sse"));
        using var transport = CreateTransport(handler);
        var (content, _, completed) = await ReadAllAsync(transport, SampleRequest());

        Assert.Equal("ok", content);
        Assert.Equal(ChatFinish.Stop, completed.Finish);
    }

    [Fact]
    public async Task NoUsage()
    {
        var handler = ReplayHandler.FromFile(FixturePath("no-usage.sse"));
        using var transport = CreateTransport(handler);
        var (_, _, completed) = await ReadAllAsync(transport, SampleRequest());

        Assert.Equal(ChatFinish.Stop, completed.Finish);
        Assert.Null(completed.Usage);
    }

    [Fact]
    public async Task ChoiceUsage()
    {
        var handler = ReplayHandler.FromFile(FixturePath("choice-usage.sse"));
        using var transport = CreateTransport(handler);
        var (_, _, completed) = await ReadAllAsync(transport, SampleRequest());

        Assert.Equal(new ChatUsage(50, 12, null, null, null), completed.Usage);
    }

    [Fact]
    public async Task CacheDetails()
    {
        var handler = ReplayHandler.FromFile(FixturePath("cache-details.sse"));
        using var transport = CreateTransport(handler);
        var (_, _, completed) = await ReadAllAsync(transport, SampleRequest());

        Assert.NotNull(completed.Usage);
        Assert.Equal(64, completed.Usage!.CacheHitTokens);
        Assert.Null(completed.Usage.CacheMissTokens);
    }

    [Fact]
    public async Task MidstreamError()
    {
        var handler = ReplayHandler.FromFile(FixturePath("midstream-error.sse"));
        using var transport = CreateTransport(handler);
        var ex = await Assert.ThrowsAsync<ChatTransportException>(() => ReadAllAsync(transport, SampleRequest()));

        Assert.Equal(ChatErrorKind.ServerError, ex.Kind);
        Assert.Equal(503, ex.StatusCode);
    }

    [Fact]
    public async Task BadJson()
    {
        var handler = ReplayHandler.FromFile(FixturePath("bad-json.sse"));
        using var transport = CreateTransport(handler);
        var ex = await Assert.ThrowsAsync<ChatTransportException>(() => ReadAllAsync(transport, SampleRequest()));

        Assert.Equal(ChatErrorKind.InvalidStream, ex.Kind);
    }

    [Fact]
    public async Task ContentFilter()
    {
        var handler = ReplayHandler.FromFile(FixturePath("content-filter.sse"));
        using var transport = CreateTransport(handler);
        var (_, _, completed) = await ReadAllAsync(transport, SampleRequest());

        Assert.Equal(ChatFinish.ContentFilter, completed.Finish);
    }

    [Fact]
    public async Task UnknownFinish()
    {
        var handler = ReplayHandler.FromFile(FixturePath("unknown-finish.sse"));
        using var transport = CreateTransport(handler);
        var (_, _, completed) = await ReadAllAsync(transport, SampleRequest());

        Assert.Equal(ChatFinish.Unknown, completed.Finish);
        Assert.Equal("weird_reason", completed.RawFinishReason);
    }

    [Fact]
    public async Task EmptyChoices()
    {
        var handler = ReplayHandler.FromFile(FixturePath("empty-choices.sse"));
        using var transport = CreateTransport(handler);
        var (content, _, completed) = await ReadAllAsync(transport, SampleRequest());

        Assert.Equal("hi", content);
        Assert.Equal(ChatFinish.Stop, completed.Finish);
        Assert.Equal(10, completed.Usage?.PromptTokens);
    }

    [Fact]
    public async Task DeepSeek_request_body()
    {
        var handler = ReplayHandler.FromFile(FixturePath("basic.sse"));
        using var transport = CreateTransport(handler);
        await ReadAllAsync(transport, SampleRequest(DeepSeekProfile("low"), maxTokens: 1000, jsonObject: true));

        Assert.Single(handler.Requests);
        var req = handler.Requests[0];
        Assert.Equal("https://api.deepseek.com/chat/completions", req.Uri);
        Assert.Equal("Bearer test-key", req.Authorization);

        using var doc = JsonDocument.Parse(req.Body);
        var names = doc.RootElement.EnumerateObject().Select(p => p.Name).ToArray();
        Assert.Equal(
            ["model", "messages", "stream", "stream_options", "max_tokens", "reasoning_effort", "response_format"],
            names);
        Assert.False(doc.RootElement.TryGetProperty("temperature", out _));
        Assert.Equal(1000, doc.RootElement.GetProperty("max_tokens").GetInt32());
        Assert.Equal("low", doc.RootElement.GetProperty("reasoning_effort").GetString());
    }

    [Fact]
    public async Task Compatible_request_body()
    {
        var handler = ReplayHandler.FromFile(FixturePath("basic.sse"));
        using var transport = CreateTransport(handler);
        await ReadAllAsync(transport, SampleRequest(CompatibleProfile(), maxTokens: 1000, jsonObject: true));

        var req = Assert.Single(handler.Requests);
        Assert.Equal("http://localhost:8080/v1/chat/completions", req.Uri);

        using var doc = JsonDocument.Parse(req.Body);
        Assert.True(doc.RootElement.TryGetProperty("max_completion_tokens", out var maxTok));
        Assert.Equal(1000, maxTok.GetInt32());
        Assert.False(doc.RootElement.TryGetProperty("reasoning_effort", out _));
        Assert.False(doc.RootElement.TryGetProperty("response_format", out _));
        Assert.False(doc.RootElement.TryGetProperty("max_tokens", out _));
    }

    [Fact]
    public async Task Full_endpoint_url_is_kept()
    {
        var handler = ReplayHandler.FromFile(FixturePath("basic.sse"));
        using var transport = CreateTransport(handler);
        await ReadAllAsync(transport, SampleRequest(CompatibleProfile("http://localhost:8080/v1/chat/completions")));

        Assert.Equal("http://localhost:8080/v1/chat/completions", Assert.Single(handler.Requests).Uri);
    }

    [Fact]
    public async Task Missing_key_sends_nothing()
    {
        var handler = ReplayHandler.FromFile(FixturePath("basic.sse"));
        using var transport = CreateTransport(handler, apiKey: null);
        var ex = await Assert.ThrowsAsync<ChatTransportException>(() => ReadAllAsync(transport, SampleRequest()));

        Assert.Equal(ChatErrorKind.MissingKey, ex.Kind);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Status_401_is_unauthorized() =>
        await AssertErrorAsync(HttpStatusCode.Unauthorized, """{"error":{"message":"secret-body-text"}}""", ChatErrorKind.Unauthorized, 401);

    [Fact]
    public async Task Status_402_is_insufficient_balance() =>
        await AssertErrorAsync(HttpStatusCode.PaymentRequired, """{"error":{"message":"secret-body-text"}}""", ChatErrorKind.InsufficientBalance, 402);

    [Fact]
    public async Task Status_403_is_forbidden() =>
        await AssertErrorAsync(HttpStatusCode.Forbidden, """{"error":{"message":"secret-body-text"}}""", ChatErrorKind.Forbidden, 403);

    [Fact]
    public async Task Status_404_is_model_not_found() =>
        await AssertErrorAsync(HttpStatusCode.NotFound, """{"error":{"message":"secret-body-text"}}""", ChatErrorKind.ModelNotFound, 404);

    [Fact]
    public async Task Status_400_reasoning_is_unsupported_parameter() =>
        await AssertErrorAsync(HttpStatusCode.BadRequest, """{"error":{"message":"unknown parameter reasoning_effort secret-body-text"}}""", ChatErrorKind.UnsupportedParameter, 400);

    [Fact]
    public async Task Status_400_model_is_model_not_found() =>
        await AssertErrorAsync(HttpStatusCode.BadRequest, """{"error":{"message":"invalid model name secret-body-text"}}""", ChatErrorKind.ModelNotFound, 400);

    [Fact]
    public async Task Status_422_other_is_bad_request() =>
        await AssertErrorAsync(HttpStatusCode.UnprocessableEntity, """{"error":{"message":"bad payload secret-body-text"}}""", ChatErrorKind.BadRequest, 422);

    [Fact]
    public async Task Retry_after_seconds()
    {
        var ex = await AssertErrorAsync(
            HttpStatusCode.TooManyRequests,
            "secret-body-text",
            ChatErrorKind.RateLimited,
            429,
            headers: new Dictionary<string, string> { ["Retry-After"] = "7" });
        Assert.Equal(TimeSpan.FromSeconds(7), ex.RetryAfter);
    }

    [Fact]
    public async Task Retry_after_ms()
    {
        var ex = await AssertErrorAsync(
            HttpStatusCode.TooManyRequests,
            "secret-body-text",
            ChatErrorKind.RateLimited,
            429,
            headers: new Dictionary<string, string> { ["retry-after-ms"] = "1500" });
        Assert.Equal(TimeSpan.FromMilliseconds(1500), ex.RetryAfter);
    }

    [Fact]
    public async Task Retry_after_long_is_reported()
    {
        var ex = await AssertErrorAsync(
            HttpStatusCode.TooManyRequests,
            "secret-body-text",
            ChatErrorKind.RateLimited,
            429,
            headers: new Dictionary<string, string> { ["Retry-After"] = "120" });
        Assert.Equal(TimeSpan.FromSeconds(120), ex.RetryAfter);
    }

    [Fact]
    public async Task Status_503_is_server_error() =>
        await AssertErrorAsync(HttpStatusCode.ServiceUnavailable, "secret-body-text", ChatErrorKind.ServerError, 503);

    [Fact]
    public async Task Connection_failure_is_network()
    {
        var handler = new ReplayHandler((_, _) => throw new HttpRequestException("secret-body-text"));
        using var transport = CreateTransport(handler);
        var ex = await Assert.ThrowsAsync<ChatTransportException>(() => ReadAllAsync(transport, SampleRequest()));

        Assert.Equal(ChatErrorKind.Network, ex.Kind);
        Assert.DoesNotContain("secret-body-text", ex.Message);
    }

    [Fact]
    public async Task Idle_timeout()
    {
        var handler = new ReplayHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var options = HttpChatTransportOptions.Default with { IdleTimeout = TimeSpan.FromSeconds(1) };
        using var transport = CreateTransport(handler, options: options);
        var ex = await Assert.ThrowsAsync<ChatTransportException>(() => ReadAllAsync(transport, SampleRequest()));

        Assert.Equal(ChatErrorKind.Timeout, ex.Kind);
    }

    [Fact]
    public async Task Response_limit()
    {
        var bigChunk = new string('a', 600);
        var sse = $"data: {{\"choices\":[{{\"delta\":{{\"content\":\"{bigChunk}\"}}}}]}}\n\n" +
                  $"data: {{\"choices\":[{{\"delta\":{{\"content\":\"{bigChunk}\"}}}}]}}\n\n" +
                  "data: [DONE]\n\n";
        var handler = ReplayHandler.FromBytes(Encoding.UTF8.GetBytes(sse));
        var options = HttpChatTransportOptions.Default with { MaxResponseBytes = 1024 };
        using var transport = CreateTransport(handler, options: options);
        var ex = await Assert.ThrowsAsync<ChatTransportException>(() => ReadAllAsync(transport, SampleRequest()));

        Assert.Equal(ChatErrorKind.ResponseTooLarge, ex.Kind);
    }

    private static async Task<ChatTransportException> AssertErrorAsync(
        HttpStatusCode status,
        string body,
        ChatErrorKind expectedKind,
        int expectedStatus,
        Dictionary<string, string>? headers = null)
    {
        var handler = new ReplayHandler((_, _) =>
        {
            var resp = new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
            if (headers is not null)
            {
                foreach (var (k, v) in headers)
                    resp.Headers.TryAddWithoutValidation(k, v);
            }
            return Task.FromResult(resp);
        });
        using var transport = CreateTransport(handler);
        var ex = await Assert.ThrowsAsync<ChatTransportException>(() => ReadAllAsync(transport, SampleRequest()));
        Assert.Equal(expectedKind, ex.Kind);
        Assert.Equal(expectedStatus, ex.StatusCode);
        Assert.DoesNotContain("secret-body-text", ex.Message);
        return ex;
    }

    private sealed record RecordedRequest(string Uri, string? Authorization, string Body);

    [Theory]
    [InlineData("https://api.deepseek.com", "https://api.deepseek.com/models")]
    [InlineData("http://localhost:8080/v1/", "http://localhost:8080/v1/models")]
    [InlineData("http://localhost:8080/v1/chat/completions", "http://localhost:8080/v1/models")]
    public async Task Lists_models_sorted_from_models_endpoint(string baseUrl, string expectedUrl)
    {
        var json = """{"object":"list","data":[{"id":"deepseek-v4-pro","object":"model"},{"id":"deepseek-flash"},{"id":""},{"name":"x"}]}""";
        var handler = ReplayHandler.FromBytes(Encoding.UTF8.GetBytes(json));
        using var transport = CreateTransport(handler);

        var models = await transport.ListModelsAsync(CompatibleProfile(baseUrl), TestContext.Current.CancellationToken);

        Assert.Equal(["deepseek-flash", "deepseek-v4-pro"], models);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(expectedUrl, request.Uri);
        Assert.Equal("Bearer test-key", request.Authorization);
    }

    [Fact]
    public async Task List_models_without_key_fails_before_sending()
    {
        var handler = ReplayHandler.FromBytes([]);
        using var transport = CreateTransport(handler, apiKey: null);

        var error = await Assert.ThrowsAsync<ChatTransportException>(
            () => transport.ListModelsAsync(DeepSeekProfile(), TestContext.Current.CancellationToken));

        Assert.Equal(ChatErrorKind.MissingKey, error.Kind);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public void Model_list_that_is_not_json_is_invalid()
    {
        var error = Assert.Throws<ChatTransportException>(() => HttpChatTransport.ParseModelIds("<html>"u8));
        Assert.Equal(ChatErrorKind.InvalidStream, error.Kind);
    }

    [Fact]
    public async Task Trace_sink_gets_request_and_events_without_key()
    {
        const string sse =
            "data: {\"choices\":[{\"index\":0,\"delta\":{\"content\":\"{\\\"items\\\":[\"}}]}\n\n" +
            "data: {\"choices\":[{\"index\":0,\"delta\":{\"content\":\"]}\"}}]}\n\n" +
            "data: {\"choices\":[{\"index\":0,\"delta\":{},\"finish_reason\":\"stop\"}]}\n\n" +
            "data: {\"choices\":[],\"usage\":{\"prompt_tokens\":10,\"completion_tokens\":5}}\n\n" +
            "data: [DONE]\n\n";
        var bytes = Encoding.UTF8.GetBytes(sse);

        using var plainTransport = CreateTransport(ReplayHandler.FromBytes(bytes), apiKey: "sk-test-SECRET-123");
        var plainResult = await ReadAllAsync(plainTransport, SampleRequest());

        var recorder = new TraceRecorder(DateTimeOffset.UtcNow);
        using var tracedTransport = CreateTransport(ReplayHandler.FromBytes(bytes), apiKey: "sk-test-SECRET-123");
        var tracedResult = await ReadAllAsync(tracedTransport, SampleRequest() with { Trace = recorder });

        Assert.Equal(plainResult.Content, tracedResult.Content);
        Assert.Equal(plainResult.Completed, tracedResult.Completed);

        Assert.NotNull(recorder.Request);
        Assert.EndsWith("/chat/completions", recorder.Request.Url);
        Assert.Equal(
            new HashSet<string>(["Content-Type", "Accept", "User-Agent"]),
            recorder.Request.Headers.Select(h => h.Name).ToHashSet());
        Assert.Contains("\"model\"", recorder.Request.Body);

        var response = recorder.BuildResponse(tracedResult.Content, tracedResult.Completed);
        Assert.Equal(4, response.Events.Count);
        var serialized = JsonSerializer.Serialize(recorder.Request) + JsonSerializer.Serialize(response);
        Assert.DoesNotContain("SECRET", serialized);
    }

    [Fact]
    public async Task Trace_sink_gets_error_status_and_prefix()
    {
        var recorder = new TraceRecorder(DateTimeOffset.UtcNow);
        var handler = new ReplayHandler((_, _) =>
        {
            var resp = new HttpResponseMessage(HttpStatusCode.TooManyRequests)
            {
                Content = new StringContent("""{"error":{"message":"slow down"}}""", Encoding.UTF8, "application/json")
            };
            resp.Headers.TryAddWithoutValidation("Retry-After", "3");
            return Task.FromResult(resp);
        });
        using var transport = CreateTransport(handler);

        var ex = await Assert.ThrowsAsync<ChatTransportException>(
            () => ReadAllAsync(transport, SampleRequest() with { Trace = recorder }));

        Assert.Equal(ChatErrorKind.RateLimited, ex.Kind);
        Assert.Equal(429, ex.StatusCode);

        var response = recorder.BuildResponse("", null);
        Assert.Equal(429, response.Status);
        Assert.Contains(response.ErrorHeaders, h => h.Name == "Retry-After" && h.Value == "3");
        Assert.NotNull(response.ErrorBodyPrefix);
        Assert.Contains("slow down", response.ErrorBodyPrefix);
    }

    private sealed class ReplayHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public List<RecordedRequest> Requests { get; } = [];

        public static ReplayHandler FromFile(string path, bool oneByteAtATime = false) =>
            FromBytes(File.ReadAllBytes(path), oneByteAtATime);

        public static ReplayHandler FromBytes(byte[] bytes, bool oneByteAtATime = false) =>
            new((_, _) =>
            {
                Stream stream = oneByteAtATime ? new SingleByteStream(bytes) : new MemoryStream(bytes);
                var resp = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(stream)
                };
                resp.Content.Headers.ContentType = new MediaTypeHeaderValue("text/event-stream");
                return Task.FromResult(resp);
            });

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new RecordedRequest(
                request.RequestUri?.ToString() ?? "",
                request.Headers.Authorization?.ToString(),
                body));
            return await respond(request, cancellationToken);
        }
    }

    private sealed class SingleByteStream(byte[] data) : Stream
    {
        private int position;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => data.Length;
        public override long Position { get => position; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count)
        {
            if (position >= data.Length || count <= 0) return 0;
            buffer[offset] = data[position++];
            return 1;
        }
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (position >= data.Length || buffer.Length == 0) return ValueTask.FromResult(0);
            buffer.Span[0] = data[position++];
            return ValueTask.FromResult(1);
        }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
