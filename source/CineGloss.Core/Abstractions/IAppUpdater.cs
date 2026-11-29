namespace CineGloss.Core.Abstractions;

public enum UpdateSupport { Installed, Portable, NotInstalled }

public sealed record AvailableUpdate(string Version);

public interface IAppUpdater
{
    UpdateSupport Support { get; }
    string? CurrentVersion { get; }
    AvailableUpdate? PendingRestart { get; }
    Task<AvailableUpdate?> CheckAsync(CancellationToken ct);
    Task DownloadAsync(AvailableUpdate update, Action<int> progress, CancellationToken ct);
    void ApplyOnExitAndRestart();
}
