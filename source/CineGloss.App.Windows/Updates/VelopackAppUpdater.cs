using CineGloss.Core.Abstractions;
using Velopack;
using Velopack.Sources;

namespace CineGloss.App.Windows.Updates;

internal sealed class VelopackAppUpdater : IAppUpdater
{
    private const string RepoUrl = "https://github.com/junhao68777-glitch/cine-gloss";
    private readonly UpdateManager manager;
    private UpdateInfo? lastInfo;

    public VelopackAppUpdater()
    {
        IUpdateSource source;
        var overrideDir = Environment.GetEnvironmentVariable("CINEGLOSS_UPDATE_SOURCE");
        if (!string.IsNullOrWhiteSpace(overrideDir) &&
            Path.IsPathFullyQualified(overrideDir) &&
            Directory.Exists(overrideDir))
        {
            source = new SimpleFileSource(new DirectoryInfo(overrideDir));
        }
        else
        {
            source = new GithubSource(RepoUrl, accessToken: null, prerelease: false);
        }

        manager = new UpdateManager(source);
    }

    public UpdateSupport Support =>
        manager.IsPortable ? UpdateSupport.Portable :
        manager.IsInstalled ? UpdateSupport.Installed :
        UpdateSupport.NotInstalled;

    public string? CurrentVersion => manager.CurrentVersion?.ToString();

    public AvailableUpdate? PendingRestart =>
        manager.UpdatePendingRestart is { } asset ? new AvailableUpdate(asset.Version.ToString()) : null;

    public async Task<AvailableUpdate?> CheckAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var info = await manager.CheckForUpdatesAsync().ConfigureAwait(false);
        lastInfo = info;
        return info is not null ? new AvailableUpdate(info.TargetFullRelease.Version.ToString()) : null;
    }

    public Task DownloadAsync(AvailableUpdate update, Action<int> progress, CancellationToken ct)
    {
        var info = lastInfo ?? throw new InvalidOperationException("No pending UpdateInfo from CheckAsync.");
        return manager.DownloadUpdatesAsync(info, progress, ct);
    }

    public void ApplyOnExitAndRestart() =>
        manager.WaitExitThenApplyUpdates(null, silent: true, restart: true);
}
