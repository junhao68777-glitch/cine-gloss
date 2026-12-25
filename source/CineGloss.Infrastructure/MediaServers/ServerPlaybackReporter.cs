using System.Collections.Concurrent;
using System.Threading.Channels;
using CineGloss.Core.Abstractions;
using CineGloss.Core.MediaServers;

namespace CineGloss.Infrastructure.MediaServers;

public sealed class ServerPlaybackReporter(IMediaServerRepository repository, IMediaServerClients clients, ISecretStore secrets,
    MediaServerStates states, IClock clock, IAppLog log) : IPlaybackReporter, IPendingProgressReplayer, IDisposable
{
    private readonly ConcurrentDictionary<long, Lazy<SendQueue>> queues = new();
    private readonly ConcurrentDictionary<string, Session> sessions = new(StringComparer.Ordinal);
    private readonly CancellationTokenSource lifetime = new();
    public event EventHandler<ServerNotice>? Notice;

    public void Started(string mediaId, TimeSpan position) => QueueReport(mediaId, position, PlaybackEvent.Started, false, false);
    public void Progress(string mediaId, TimeSpan position, bool paused) => QueueReport(mediaId, position, PlaybackEvent.Progress, paused, false);
    public void Stopped(string mediaId, TimeSpan position, bool completed) => QueueReport(mediaId, position, PlaybackEvent.Stopped, false, completed);

    private void QueueReport(string mediaId, TimeSpan position, PlaybackEvent kind, bool paused, bool completed)
    {
        if (repository.FindMediaById(mediaId) is not { } media)
            return;
        var recorded = clock.UtcNow;
        var queue = QueueFor(media.ServerRowId);
        queue.Enqueue(async () =>
        {
            var session = kind == PlaybackEvent.Started ? sessions[mediaId] = new() : sessions.GetOrAdd(mediaId, _ => new());
            try
            {
                if (repository.Find(media.ServerRowId) is not { } server || server.State == ServerState.Expired)
                    return;
                var token = secrets.Read(MediaServerSecrets.TokenKey(server.ServerId));
                if (string.IsNullOrEmpty(token))
                {
                    Expire(server);
                    return;
                }
                var pending = new PendingProgress(mediaId, media.ItemId, media.MediaSourceId, position, completed, recorded);
                try
                {
                    var client = clients.Get(server.Kind);
                    var connection = new ServerConnection(server.Kind, server.Address, server.UserId, token);
                    await client.ReportAsync(connection, new(kind, media.ItemId, media.MediaSourceId, position.Ticks, paused, session.Id), lifetime.Token).ConfigureAwait(false);
                    if (completed)
                        await client.MarkPlayedAsync(connection, media.ItemId, lifetime.Token).ConfigureAwait(false);
                    repository.MarkPushed(mediaId, clock.UtcNow);
                    repository.DeletePending(mediaId);
                }
                catch (MediaServerException exception) when (exception.Error == MediaServerError.Unauthorized) { Expire(server); }
                catch (Exception exception) when (exception is HttpRequestException or TimeoutException or MediaServerException { Error: MediaServerError.Unreachable })
                {
                    repository.SavePending(pending);
                    UpdateState(server, ServerState.Offline);
                    if (!session.Notified)
                    {
                        session.Notified = true;
                        Notice?.Invoke(this, new(server.Id, server.Name, ServerNoticeKind.ProgressDeferred));
                    }
                }
            }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
            catch (Exception exception) { log.Write("mediaserver", $"report {exception.GetType().Name}"); }
            finally
            {
                if (kind == PlaybackEvent.Stopped)
                    sessions.TryRemove(mediaId, out _);
            }
        });
    }

    public Task ReplayAsync(long serverRowId, CancellationToken ct)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var queue = QueueFor(serverRowId);
        if (!queue.Enqueue(async () =>
        {
            try
            {
                await ReplayCoreAsync(serverRowId, ct).ConfigureAwait(false);
                completion.TrySetResult();
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { completion.TrySetCanceled(ct); }
            catch (Exception exception) { completion.TrySetException(exception); }
        }))
            completion.TrySetCanceled();
        return completion.Task.WaitAsync(ct);
    }

    private SendQueue QueueFor(long serverRowId) => queues.GetOrAdd(serverRowId, _ => new(() => new())).Value;

    private async Task ReplayCoreAsync(long serverRowId, CancellationToken ct)
    {
        if (repository.Find(serverRowId) is not { } server || secrets.Read(MediaServerSecrets.TokenKey(server.ServerId)) is not { Length: > 0 } token)
            return;
        var client = clients.Get(server.Kind);
        var connection = new ServerConnection(server.Kind, server.Address, server.UserId, token);
        foreach (var item in repository.ListPending(serverRowId))
        {
            ct.ThrowIfCancellationRequested();
            // The record can be deleted while earlier items are being sent, so check again before each request.
            if (!IsStillPending(serverRowId, item.MediaId))
                continue;
            var remote = await client.GetUserDataAsync(connection, item.ItemId, ct).ConfigureAwait(false);
            if (ProgressConflictResolver.ResolvePending(item, remote) == PendingDecision.Replay && IsStillPending(serverRowId, item.MediaId))
            {
                var report = new PlaybackReport(PlaybackEvent.Started, item.ItemId, item.MediaSourceId,
                    item.Position.Ticks, false, Guid.NewGuid().ToString("N"));
                await client.ReportAsync(connection, report, ct).ConfigureAwait(false);
                await client.ReportAsync(connection, report with { Event = PlaybackEvent.Stopped }, ct).ConfigureAwait(false);
                if (item.Completed)
                    await client.MarkPlayedAsync(connection, item.ItemId, ct).ConfigureAwait(false);
                repository.MarkPushed(item.MediaId, clock.UtcNow);
            }
            repository.DeletePending(item.MediaId);
        }
    }

    private bool IsStillPending(long serverRowId, string mediaId) =>
        repository.ListPending(serverRowId).Any(item => item.MediaId == mediaId);

    private void Expire(MediaServerInfo server)
    {
        UpdateState(server, ServerState.Expired);
        Notice?.Invoke(this, new(server.Id, server.Name, ServerNoticeKind.LoginExpired));
    }

    private void UpdateState(MediaServerInfo server, ServerState state)
    {
        repository.SetState(server.Id, state, clock.UtcNow);
        if (repository.Find(server.Id) is not null)
            states.Set(new(server.Id, server.ServerId, server.Name, server.Kind, state));
    }

    public void Dispose()
    {
        lifetime.Cancel();
        foreach (var queue in queues.Values)
            queue.Value.Complete();
    }

    private sealed class Session
    {
        public string Id { get; } = Guid.NewGuid().ToString("N");
        public bool Notified { get; set; }
    }

    private sealed class SendQueue
    {
        private readonly Channel<Func<Task>> channel = Channel.CreateUnbounded<Func<Task>>(new() { SingleReader = true });
        public SendQueue() => _ = Task.Run(DrainAsync);
        public bool Enqueue(Func<Task> send) => channel.Writer.TryWrite(send);
        public void Complete() => channel.Writer.TryComplete();
        private async Task DrainAsync()
        {
            await foreach (var send in channel.Reader.ReadAllAsync().ConfigureAwait(false))
                await send().ConfigureAwait(false);
        }
    }
}
