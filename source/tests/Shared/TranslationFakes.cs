using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Cache;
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

public sealed class MemoryTranslationStore : ITranslationStore
{
    private readonly object gate = new();
    private long nextId = 1;
    private long promoteSeq = 1;
    private readonly List<(TranslationRevision Rev, long CompletedSeq)> revisions = [];
    private readonly Dictionary<long, Dictionary<int, CueResult>> results = [];
    private readonly Dictionary<string, (string TrackId, string SourceHash)> links = new(StringComparer.Ordinal);

    public TranslationRevision? Find(string cacheKey, RevisionState state)
    {
        lock (gate)
        {
            for (var i = revisions.Count - 1; i >= 0; i--)
            {
                if (revisions[i].Rev.CacheKey == cacheKey && revisions[i].Rev.State == state)
                    return revisions[i].Rev;
            }
            return null;
        }
    }

    public TranslationRevision? LatestReadyForSource(string sourceHash, string excludeCacheKey)
    {
        lock (gate)
        {
            return revisions
                .Where(r => r.Rev.SourceHash == sourceHash && r.Rev.State == RevisionState.Ready && r.Rev.CacheKey != excludeCacheKey)
                .OrderByDescending(r => r.CompletedSeq)
                .Select(r => r.Rev)
                .FirstOrDefault();
        }
    }

    public TranslationRevision CreateBuilding(
        string sourceHash,
        string fingerprint,
        string cacheKey,
        GlossaryLock? glossary,
        int cueCount,
        DateTimeOffset now)
    {
        lock (gate)
        {
            if (revisions.Any(r => r.Rev.CacheKey == cacheKey && r.Rev.State == RevisionState.Building))
                throw new InvalidOperationException("Duplicate building revision for cache key.");
            var rev = new TranslationRevision(nextId++, sourceHash, fingerprint, cacheKey, glossary, RevisionState.Building, cueCount, now);
            revisions.Add((rev, 0));
            results[rev.Id] = [];
            return rev;
        }
    }

    public void SaveResults(long revisionId, IReadOnlyList<CueResult> items)
    {
        lock (gate)
        {
            var dict = results[revisionId];
            foreach (var item in items)
                dict[item.CueIndex] = item;
        }
    }

    public IReadOnlyDictionary<int, CueResult> LoadResults(long revisionId)
    {
        lock (gate)
            return new Dictionary<int, CueResult>(results[revisionId]);
    }

    public int CountResults(long revisionId)
    {
        lock (gate)
            return results[revisionId].Count;
    }

    public void Promote(long revisionId)
    {
        lock (gate)
        {
            var idx = revisions.FindIndex(r => r.Rev.Id == revisionId);
            if (idx < 0)
                throw new InvalidOperationException($"Revision {revisionId} not found.");
            var cacheKey = revisions[idx].Rev.CacheKey;
            for (var i = 0; i < revisions.Count; i++)
            {
                if (i != idx && revisions[i].Rev.CacheKey == cacheKey && revisions[i].Rev.State == RevisionState.Ready)
                    revisions[i] = (revisions[i].Rev with { State = RevisionState.Superseded }, revisions[i].CompletedSeq);
            }
            revisions[idx] = (revisions[idx].Rev with { State = RevisionState.Ready }, promoteSeq++);
        }
    }

    public void LinkMedia(string mediaId, string trackId, string sourceHash)
    {
        lock (gate)
            links[mediaId] = (trackId, sourceHash);
    }

    public string? LinkedSourceHash(string mediaId)
    {
        lock (gate)
            return links.TryGetValue(mediaId, out var v) ? v.SourceHash : null;
    }
}
