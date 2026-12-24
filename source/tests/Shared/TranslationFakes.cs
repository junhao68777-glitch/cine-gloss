using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Core.Translation.Running;
using CineGloss.Core.Translation.Tracing;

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
    private readonly Dictionary<TranslationJobKey, TrackLink> links = new();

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
        DateTimeOffset now,
        RevisionReference? reference)
    {
        lock (gate)
        {
            if (revisions.Any(r => r.Rev.CacheKey == cacheKey && r.Rev.State == RevisionState.Building))
                throw new InvalidOperationException("Duplicate building revision for cache key.");
            var rev = new TranslationRevision(nextId++, sourceHash, fingerprint, cacheKey, glossary, RevisionState.Building, cueCount, now)
            {
                Reference = reference,
            };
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

    public void LinkMedia(TrackLink link)
    {
        lock (gate)
            links[new TranslationJobKey(link.MediaId, link.TrackId)] = link;
    }

    public IReadOnlyList<TrackLink> LinkedTracks(string mediaId)
    {
        lock (gate)
            return links.Values.Where(link => link.MediaId == mediaId).OrderByDescending(link => link.LinkedUtc).ToArray();
    }
}

public sealed class ManualDelay : IDelay
{
    private readonly object gate = new();
    private readonly List<TimeSpan> waits = [];
    private TaskCompletionSource? hold;

    public IReadOnlyList<TimeSpan> Waits
    {
        get { lock (gate) return waits.ToArray(); }
    }

    public void HoldNext()
    {
        lock (gate)
            hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public void Release()
    {
        TaskCompletionSource? tcs;
        lock (gate)
        {
            tcs = hold;
            hold = null;
        }
        tcs?.TrySetResult();
    }

    public Task DelayAsync(TimeSpan delay, CancellationToken ct)
    {
        TaskCompletionSource? tcs;
        lock (gate)
        {
            waits.Add(delay);
            tcs = hold;
        }

        if (tcs is null)
            return Task.CompletedTask;

        return tcs.Task.WaitAsync(ct);
    }
}

public sealed class MemoryLog : IAppLog
{
    private readonly object gate = new();
    private readonly List<(string EventName, string Fields)> entries = [];

    public IReadOnlyList<(string EventName, string Fields)> Entries
    {
        get { lock (gate) return entries.ToArray(); }
    }

    public void Write(string eventName, string fields)
    {
        lock (gate)
            entries.Add((eventName, fields));
    }
}

public sealed class RecordingBatchObserver : IBatchObserver
{
    public List<(int Attempt, bool IsRetry)> Attempts { get; } = [];
    public List<int> ReceivedCounts { get; } = [];
    public List<IReadOnlyList<CueResult>> AcceptedBatches { get; } = [];
    public List<BatchAttemptUsage> Usages { get; } = [];
    public List<BatchAttemptFailure> Failures { get; } = [];
    public List<long> TraceIds { get; } = [];

    public void Attempting(int attempt, bool isRetry) => Attempts.Add((attempt, isRetry));

    public void Received(int itemCount) => ReceivedCounts.Add(itemCount);

    public void Accepted(IReadOnlyList<CueResult> results) => AcceptedBatches.Add(results);

    public void Usage(BatchAttemptUsage usage) => Usages.Add(usage);

    public void AttemptFailed(BatchAttemptFailure failure) => Failures.Add(failure);

    public void TraceSaved(long traceId) => TraceIds.Add(traceId);
}

public sealed class MemoryRequestTraceStore : IRequestTraceStore
{
    private readonly object gate = new();
    private long nextId = 1;

    public List<(long Id, TraceRecord Record)> Saved { get; } = [];
    public List<long> Pruned { get; } = [];
    public List<(long RevisionId, TraceBatchGroup Group)> Groups { get; } = [];
    public Dictionary<string, long> SeriesLatest { get; } = new(StringComparer.Ordinal);
    public HashSet<long> Missing { get; } = [];
    public int RecordedBatchesCalls { get; private set; }
    public long TotalBytesValue { get; set; }
    public string RootDirectory { get; set; } = "memory";

    public void Save(TraceRecord record, Action<long>? onSaved = null)
    {
        long id;
        lock (gate)
        {
            id = nextId++;
            Saved.Add((id, record));
            if (record.Kind == TraceKind.Series && record.Series is { } series)
                SeriesLatest[series.SeriesKey] = id;
        }
        onSaved?.Invoke(id);
    }

    public IReadOnlyList<TraceBatchGroup> RecordedBatches(long revisionId, int firstCue, int lastCue)
    {
        lock (gate)
        {
            RecordedBatchesCalls++;
            return Groups
                .Where(g => g.RevisionId == revisionId && g.Group.LastCue >= firstCue && g.Group.FirstCue <= lastCue)
                .OrderBy(g => g.Group.FirstCue)
                .ThenBy(g => g.Group.AttemptIds.Count > 0 ? g.Group.AttemptIds[0] : long.MaxValue)
                .Select(g => g.Group)
                .ToArray();
        }
    }

    public long? LatestSeries(string seriesKey)
    {
        lock (gate)
            return SeriesLatest.TryGetValue(seriesKey, out var id) ? id : null;
    }

    public Task<TraceRecord?> ReadAsync(long id, CancellationToken ct)
    {
        lock (gate)
        {
            if (Missing.Contains(id))
                return Task.FromResult<TraceRecord?>(null);
            var item = Saved.FirstOrDefault(s => s.Id == id);
            return Task.FromResult<TraceRecord?>(item.Record);
        }
    }

    public string? FilePath(long id)
    {
        lock (gate)
        {
            if (Missing.Contains(id) || Saved.All(s => s.Id != id))
                return null;
            return Path.Combine(RootDirectory, $"{id}.json.gz");
        }
    }

    public void PruneAfterPromote(long revisionId)
    {
        lock (gate)
            Pruned.Add(revisionId);
    }

    public long TotalBytes() => TotalBytesValue;
}

public sealed class FakeNetworkStatus(NetworkConnection initial = NetworkConnection.Other) : INetworkStatus
{
    private readonly NetworkStatusTracker tracker = new(initial);

    public NetworkState Current => tracker.Current;

    public event EventHandler? Changed
    {
        add => tracker.Changed += value;
        remove => tracker.Changed -= value;
    }

    public void Set(NetworkConnection connection) => tracker.Report(connection);
}
