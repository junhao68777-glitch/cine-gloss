using System.Net;
using System.Text.Json;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Chat;
using CineGloss.Infrastructure.Translation;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Translation;

public sealed class DeepSeekSearchProviderTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Request_body_and_mapping()
    {
        using var search = Create(async (request, ct) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("https://api.deepseek.com/v1/tools/search", request.RequestUri!.AbsoluteUri);
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            Assert.Equal("test-key", request.Headers.Authorization.Parameter);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            Assert.Equal("Sample 中文译名", body.RootElement.GetProperty("query").GetString());
            Assert.Equal(5, body.RootElement.GetProperty("count").GetInt32());
            Assert.False(body.RootElement.GetProperty("need_content").GetBoolean());
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"results":[{"title":"Sample","url":"https://example.test","snippet":"short","summary":"reference"}]}""")
            };
        });
        var hit = Assert.Single(await search.SearchAsync("Sample 中文译名", 5, Token));
        Assert.Equal("Sample", hit.Title);
        Assert.Equal("https://example.test", hit.Url);
        Assert.Equal("reference", hit.Snippet);
    }

    [Fact]
    public async Task Long_query_is_truncated_to_128()
    {
        using var search = Create(async (request, ct) =>
        {
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            Assert.Equal(new string('剧', 128), body.RootElement.GetProperty("query").GetString());
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"results":[]}""") };
        });
        Assert.Empty(await search.SearchAsync(new string('剧', 150), 5, Token));
    }

    [Theory]
    [InlineData(401, ChatErrorKind.Unauthorized)]
    [InlineData(429, ChatErrorKind.RateLimited)]
    [InlineData(503, ChatErrorKind.ServerError)]
    public async Task Errors_are_classified(int status, ChatErrorKind kind)
    {
        using var search = Create((_, _) => Task.FromResult(new HttpResponseMessage((HttpStatusCode)status)));
        var error = await Assert.ThrowsAsync<ChatTransportException>(() => search.SearchAsync("Sample", 5, Token));
        Assert.Equal(kind, error.Kind);
        Assert.Equal(status, error.StatusCode);
    }

    private static DeepSeekSearchProvider Create(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
    {
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "test-key");
        return new DeepSeekSearchProvider(new Handler(respond), secrets, HttpChatTransportOptions.Default);
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            respond(request, cancellationToken);
    }
}
