namespace CineGloss.Core.Library;

public enum RootScanPhase { Waiting, Scanning, Done, Offline }

public sealed record RootScanState(long RootId, string Path, RootScanPhase Phase, int CheckedFiles);

public sealed record LibraryScanStatus(bool IsScanning, IReadOnlyList<RootScanState> Roots, int Added, int Missing)
{
    public static LibraryScanStatus Idle { get; } = new(false, [], 0, 0);
}
