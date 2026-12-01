using CineGloss.Core.Translation.Tracing;

namespace CineGloss.Core.Translation.Chat;

public interface IChatTransport
{
    IAsyncEnumerable<ChatStreamUpdate> StreamAsync(ChatRequest request, CancellationToken ct);
}

public interface IModelCatalog
{
    /// <summary>Model ids the service offers (GET <c>/models</c>), sorted; throws when the service cannot be reached.</summary>
    Task<IReadOnlyList<string>> ListModelsAsync(ModelProfile profile, CancellationToken ct);
}

public sealed record ChatRequest(
    ModelProfile Profile,
    string SystemPrompt,
    string UserContent,
    int MaxTokens,
    bool JsonObject)
{
    public IChatTraceSink? Trace { get; init; }
}

public abstract record ChatStreamUpdate
{
    public sealed record Content(string Text) : ChatStreamUpdate;
    public sealed record Reasoning(int Characters) : ChatStreamUpdate;
    public sealed record Completed(ChatFinish Finish, string? RawFinishReason, ChatUsage? Usage) : ChatStreamUpdate;
}

public enum ChatFinish
{
    Stop,
    Length,
    ContentFilter,
    ToolCalls,
    InsufficientResource,
    Aborted,
    Unknown
}

public sealed record ChatUsage(
    int PromptTokens,
    int CompletionTokens,
    int? ReasoningTokens,
    int? CacheHitTokens,
    int? CacheMissTokens);

public enum ChatErrorKind
{
    Network,
    Timeout,
    RateLimited,
    ServerError,
    Unauthorized,
    Forbidden,
    InsufficientBalance,
    ModelNotFound,
    UnsupportedParameter,
    BadRequest,
    InvalidStream,
    ResponseTooLarge,
    MissingKey
}

public sealed class ChatTransportException(ChatErrorKind kind, int? statusCode, TimeSpan? retryAfter)
    : Exception($"chat transport failed: {kind} {statusCode}")
{
    public ChatErrorKind Kind { get; } = kind;
    public int? StatusCode { get; } = statusCode;
    public TimeSpan? RetryAfter { get; } = retryAfter;

    public bool IsConfigurationError => Kind is ChatErrorKind.Unauthorized or ChatErrorKind.Forbidden
        or ChatErrorKind.InsufficientBalance or ChatErrorKind.ModelNotFound
        or ChatErrorKind.UnsupportedParameter or ChatErrorKind.MissingKey;

    public bool IsRetryable => Kind is ChatErrorKind.Network or ChatErrorKind.Timeout
        or ChatErrorKind.RateLimited or ChatErrorKind.ServerError or ChatErrorKind.InvalidStream;
}
