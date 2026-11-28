using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Chat;
using Xunit;

namespace CineGloss.Core.Tests.Translation;

public sealed class ConnectionTesterTests
{
    private static ModelProfile SampleProfile(string? effort = "low", int maxOutput = 393_216) =>
        new(ChatProvider.DeepSeek, new Uri("https://api.deepseek.com"), "deepseek-flash", 1_000_000, maxOutput, effort);

    [Fact]
    public async Task Success_reports_model_and_time()
    {
        var transport = new FakeChatTransport();
        transport.EnqueueContent("OK");
        var ticks = new Queue<long>([0, 120]);
        var tester = new ConnectionTester(transport, () => ticks.Dequeue());

        var result = await tester.TestAsync(SampleProfile("low", 393_216), TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Equal("deepseek-flash", result.Model);
        Assert.Equal(TimeSpan.FromMilliseconds(120), result.Elapsed);
        Assert.Null(result.Error);
        Assert.Null(result.StatusCode);

        var req = Assert.Single(transport.Requests);
        Assert.Equal(17408 + 64, req.MaxTokens);
        Assert.False(req.JsonObject);
        Assert.Equal("You are a connectivity check. Reply with the single word OK.", req.SystemPrompt);
        Assert.Equal("ping", req.UserContent);
    }

    [Fact]
    public async Task Failure_reports_kind_and_status()
    {
        var transport = new FakeChatTransport();
        transport.EnqueueError(ChatErrorKind.Unauthorized, 401);
        var ticks = new Queue<long>([10, 50]);
        var tester = new ConnectionTester(transport, () => ticks.Dequeue());

        var result = await tester.TestAsync(SampleProfile(), TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Equal(ChatErrorKind.Unauthorized, result.Error);
        Assert.Equal(401, result.StatusCode);
    }
}
