using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;

namespace CineGloss.Infrastructure.MediaServers;

public sealed class MediaServerSyncService(IMediaServerRepository repository, IMediaServerClients clients, ISecretStore secrets,
    IWatchHistoryRepository history, MediaServerStates states, ServerImageCache images, IPendingProgressReplayer pending,
    IClock clock, IAppLog log) : IServerSyncRunner
{
    private const int PageSize = 500;

    public async Task<ServerSyncResult> SyncAsync(long serverRowId, IProgress<int> readItems, CancellationToken ct)
    {
        var server = repository.Find(serverRowId);
        if (server is null)
            return new(ServerState.Offline, 0, 0, 0);
        ServerSyncApplied? applied = null;
        try
        {
            var token = secrets.Read(MediaServerSecrets.TokenKey(server.ServerId));
            if (string.IsNullOrEmpty(token))
                return Finish(server, ServerState.Expired, applied);
            var client = clients.Get(server.Kind);
            var connection = new ServerConnection(server.Kind, server.Address, server.UserId, token);
            var oldLibraries = repository.ListLibraries(serverRowId).ToDictionary(library => library.Id);
            var current = await client.GetLibrariesAsync(connection, ct).ConfigureAwait(false);
            var libraries = current.Select(library => library with
            {
                IsSelected = oldLibraries.TryGetValue(library.Id, out var oldLibrary) && oldLibrary.IsSelected
            }).ToArray();
            repository.SaveLibraries(serverRowId, libraries);
            var batch = await ReadBatchAsync(client, connection, libraries, readItems, ct).ConfigureAwait(false);
            applied = repository.ApplySync(serverRowId, batch, clock.UtcNow);
            await images.SaveAsync(client, connection, server.ServerId, applied.ImagesToFetch, ct).ConfigureAwait(false);
            await images.SaveFramesAsync(client, connection, server.ServerId, applied.FramesToFetch, ct).ConfigureAwait(false);
            foreach (var item in applied.Progress)
            {
                var decision = ProgressConflictResolver.Resolve(history.Find(item.MediaId), repository.GetPushedUtc(item.MediaId),
                    repository.GetHistoryDeletedUtc(item.MediaId), item.UserData);
                if (decision == RemoteDecision.TakeRemote)
                    repository.ApplyRemoteProgress(item.MediaId, ProgressConflictResolver.ToRecord(item.MediaId, item.UserData, item.Duration));
            }
            await pending.ReplayAsync(serverRowId, ct).ConfigureAwait(false);
            return Finish(server, ServerState.Online, applied);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception exception)
        {
            var error = exception is MediaServerException remote ? remote.Error : MediaServerError.Failed;
            log.Write("mediaserver", $"{server.Kind} sync {error}");
            return Finish(server, error == MediaServerError.Unauthorized ? ServerState.Expired : ServerState.Offline, applied);
        }
    }

    private ServerSyncResult Finish(MediaServerInfo server, ServerState state, ServerSyncApplied? applied)
    {
        repository.SetState(server.Id, state, clock.UtcNow);
        if (repository.Find(server.Id) is { } current)
            states.Set(new(current.Id, current.ServerId, current.Name, current.Kind, state));
        return new(state, applied?.Added ?? 0, applied?.Updated ?? 0, applied?.Missing ?? 0);
    }

    private static async Task<ServerSyncBatch> ReadBatchAsync(IMediaServerClient client, ServerConnection connection,
        IReadOnlyList<ServerLibrary> libraries, IProgress<int> readItems, CancellationToken ct)
    {
        var titles = new Dictionary<string, ServerTitleWrite>(StringComparer.Ordinal);
        var media = new Dictionary<string, ServerMediaWrite>(StringComparer.Ordinal);
        var totalRead = 0;
        foreach (var library in libraries.Where(library => library.IsSelected))
        {
            if (library.Kind == MediaKind.Movie)
            {
                foreach (var item in await ReadAsync(library.Id, ServerItemType.Movie).ConfigureAwait(false))
                {
                    titles[item.Id] = new(item, MediaKind.Movie);
                    media.TryAdd(item.Id, new(item, null, library.Id));
                }
                continue;
            }

            var series = await ReadAsync(library.Id, ServerItemType.Series).ConfigureAwait(false);
            var seriesIds = series.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var item in series)
                titles[item.Id] = new(item, MediaKind.Tv);
            foreach (var item in await ReadAsync(library.Id, ServerItemType.Episode).ConfigureAwait(false))
                if (item.SeriesId is { } seriesId && seriesIds.Contains(seriesId))
                    media.TryAdd(item.Id, new(item, seriesId, library.Id));
        }
        return new(titles.Values.ToArray(), media.Values.ToArray());

        async Task<List<ServerItem>> ReadAsync(string libraryId, ServerItemType type)
        {
            var items = new List<ServerItem>();
            for (var start = 0; ; start += PageSize)
            {
                var page = await client.GetItemsAsync(connection, new(libraryId, type, start, PageSize), ct).ConfigureAwait(false);
                items.AddRange(page.Items);
                totalRead += page.Items.Count;
                readItems.Report(totalRead);
                if (start + PageSize >= page.TotalCount)
                    return items;
            }
        }
    }
}

public sealed class EmptyPendingProgressReplayer : IPendingProgressReplayer
{
    public Task ReplayAsync(long serverRowId, CancellationToken ct) => Task.CompletedTask;
}
