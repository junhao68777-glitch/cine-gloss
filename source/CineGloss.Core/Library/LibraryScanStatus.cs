namespace CineGloss.Core.Library;

public enum RootScanPhase { Waiting, Scanning, Done, Offline }

public sealed record RootScanState(long RootId, string Path, RootScanPhase Phase, int CheckedFiles);

public enum SyncPhase { Waiting, Syncing, Done, Offline, Expired }

public sealed record ServerSyncState(long ServerId, string Name, MediaServers.ServerKind Kind,
    SyncPhase Phase, int ReadItems);

public sealed record LibraryScanStatus(bool IsScanning, IReadOnlyList<RootScanState> Roots, int Added, int Missing)
{
    public IReadOnlyList<ServerSyncState> Servers { get; init; } = [];
    public static LibraryScanStatus Idle { get; } = new(false, [], 0, 0);
}
