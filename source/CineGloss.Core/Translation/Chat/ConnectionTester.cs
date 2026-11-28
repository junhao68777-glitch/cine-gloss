namespace CineGloss.Core.Translation.Chat;

public sealed record ConnectionTestResult(
    bool Success,
    string Model,
    TimeSpan Elapsed,
    ChatErrorKind? Error,
    int? StatusCode);

public sealed class ConnectionTester(IChatTransport transport, Func<long> timestamp)
{
    private const string SystemPrompt = "You are a connectivity check. Reply with the single word OK.";
    private const string UserPrompt = "ping";

    public async Task<ConnectionTestResult> TestAsync(ModelProfile profile, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(profile);

        var start = timestamp();
        var maxTokens = Math.Min(profile.MaxOutputTokens, ReasoningEfforts.ReserveTokens(profile.ReasoningEffort) + 64);
        var request = new ChatRequest(profile, SystemPrompt, UserPrompt, maxTokens, JsonObject: false);

        try
        {
            ChatFinish? finish = null;
            await foreach (var update in transport.StreamAsync(request, ct).ConfigureAwait(false))
            {
                if (update is ChatStreamUpdate.Completed completed)
                    finish = completed.Finish;
            }

            var elapsed = TimeSpan.FromMilliseconds(Math.Max(0, timestamp() - start));
            return finish is ChatFinish.Stop or ChatFinish.Length
                ? new ConnectionTestResult(true, profile.Model, elapsed, null, null)
                : new ConnectionTestResult(false, profile.Model, elapsed, ChatErrorKind.InvalidStream, null);
        }
        catch (ChatTransportException ex)
        {
            var elapsed = TimeSpan.FromMilliseconds(Math.Max(0, timestamp() - start));
            return new ConnectionTestResult(false, profile.Model, elapsed, ex.Kind, ex.StatusCode);
        }
    }
}
