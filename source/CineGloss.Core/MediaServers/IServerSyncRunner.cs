namespace CineGloss.Core.MediaServers;

public sealed record ServerSyncResult(ServerState State, int Added, int Updated, int Missing);

public interface IServerSyncRunner
{
    Task<ServerSyncResult> SyncAsync(long serverRowId, IProgress<int> readItems, CancellationToken ct);
}

public interface IPendingProgressReplayer
{
    Task ReplayAsync(long serverRowId, CancellationToken ct);
}
