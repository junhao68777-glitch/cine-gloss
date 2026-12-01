using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Tracing;
using Xunit;

namespace CineGloss.Core.Tests.Translation;

public sealed class TraceRecorderTests
{
    [Fact]
    public void Records_events_with_first_data_time()
    {
        var sentUtc = new DateTimeOffset(2026, 12, 1, 4, 0, 0, TimeSpan.Zero);
        var recorder = new TraceRecorder(sentUtc);

        recorder.RequestSent(
            "POST",
            "https://api.example.com/v1/chat/completions?key=s",
            [
                new("Authorization", "Bearer sk-123"),
                new("Content-Type", "application/json")
            ],
            "{}");
        recorder.ResponseStarted(200, []);
        recorder.StreamEvent("""{"a":1}""");
        recorder.StreamEvent("""{"a":2}""");
        recorder.StreamEvent("""{"a":3}""");

        var usage = new ChatUsage(100, 30, 0, 80, 20);
        var completed = new ChatStreamUpdate.Completed(ChatFinish.Stop, "stop", usage);
        var response = recorder.BuildResponse("{}", completed);

        Assert.NotNull(recorder.Request);
        Assert.DoesNotContain(recorder.Request.Headers, h => h.Name.Equals("Authorization", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("key=••••", recorder.Request.Url);
        Assert.Equal(3, response.Events.Count);
        Assert.True(response.Events[0].Ms <= response.Events[1].Ms);
        Assert.True(response.Events[1].Ms <= response.Events[2].Ms);
        Assert.Equal(response.Events[0].Ms, response.FirstDataMs);
        Assert.Equal(200, response.Status);
        Assert.Equal("stop", response.FinishReason);
        Assert.Equal(usage, response.Usage);
    }

    [Fact]
    public void Error_keeps_status_headers_and_prefix()
    {
        var recorder = new TraceRecorder(DateTimeOffset.UtcNow);
        recorder.ResponseStarted(429, [new("Retry-After", "3")]);
        recorder.ErrorBody("""{"error":1}""");

        var response = recorder.BuildResponse("", null);

        Assert.Equal(429, response.Status);
        Assert.Equal([new TraceHeader("Retry-After", "3")], response.ErrorHeaders);
        Assert.Equal("""{"error":1}""", response.ErrorBodyPrefix);
        Assert.Empty(response.Events);
        Assert.Null(response.FirstDataMs);
        Assert.Null(response.FinishReason);
    }
}
