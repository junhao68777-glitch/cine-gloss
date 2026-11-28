using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation.Chat;

public sealed class MemorySecretStore : ISecretStore
{
    private readonly ConcurrentDictionary<string, string> secrets = new(StringComparer.Ordinal);

    public string? Read(string key) => secrets.TryGetValue(key, out var value) ? value : null;

    public void Write(string key, string secret) => secrets[key] = secret;

    public void Delete(string key) => secrets.TryRemove(key, out _);
}

public sealed class FakeChatTransport : IChatTransport
{
    private readonly object gate = new();
    private readonly Queue<Func<ChatRequest, CancellationToken, IAsyncEnumerable<ChatStreamUpdate>>> queue = new();
    private readonly List<ChatRequest> requests = [];

    public IReadOnlyList<ChatRequest> Requests
    {
        get { lock (gate) return requests.ToArray(); }
    }

    public Func<ChatRequest, IEnumerable<ChatStreamUpdate>>? Fallback { get; set; }

    public void Enqueue(Func<ChatRequest, IEnumerable<ChatStreamUpdate>> responder)
    {
        lock (gate)
            queue.Enqueue((req, ct) => ToAsync(responder(req), ct));
    }

    public void EnqueueContent(string content, ChatFinish finish = ChatFinish.Stop, ChatUsage? usage = null) =>
        Enqueue(_ =>
        [
            new ChatStreamUpdate.Content(content),
            new ChatStreamUpdate.Completed(finish, finish.ToString().ToLowerInvariant(), usage)
        ]);

    public void EnqueueError(ChatErrorKind kind, int? status = null, TimeSpan? retryAfter = null)
    {
        lock (gate)
            queue.Enqueue((_, _) => ThrowAsync(new ChatTransportException(kind, status, retryAfter)));
    }

    public void EnqueueHang()
    {
        lock (gate)
            queue.Enqueue((_, ct) => HangAsync(ct));
    }

    public IAsyncEnumerable<ChatStreamUpdate> StreamAsync(ChatRequest request, CancellationToken ct)
    {
        Func<ChatRequest, CancellationToken, IAsyncEnumerable<ChatStreamUpdate>> responder;
        lock (gate)
        {
            requests.Add(request);
            if (queue.Count > 0)
            {
                responder = queue.Dequeue();
            }
            else if (Fallback is not null)
            {
                var fb = Fallback;
                responder = (req, token) => ToAsync(fb(req), token);
            }
            else
            {
                throw new InvalidOperationException("FakeChatTransport queue is empty and no Fallback is set.");
            }
        }

        return responder(request, ct);
    }

    private static async IAsyncEnumerable<ChatStreamUpdate> ToAsync(
        IEnumerable<ChatStreamUpdate> items,
        [EnumeratorCancellation] CancellationToken ct)
    {
        await Task.Yield();
        foreach (var item in items)
        {
            ct.ThrowIfCancellationRequested();
            yield return item;
        }
    }

    private static async IAsyncEnumerable<ChatStreamUpdate> ThrowAsync(Exception exception)
    {
        await Task.Yield();
        throw exception;
#pragma warning disable CS0162
        yield break;
#pragma warning restore CS0162
    }

    private static async IAsyncEnumerable<ChatStreamUpdate> HangAsync([EnumeratorCancellation] CancellationToken ct)
    {
        await Task.Delay(Timeout.Infinite, ct);
        yield break;
    }
}
