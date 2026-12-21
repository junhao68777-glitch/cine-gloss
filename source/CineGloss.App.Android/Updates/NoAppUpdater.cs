using CineGloss.Core.Abstractions;

namespace CineGloss.App.Android.Updates;

internal sealed class NoAppUpdater : IAppUpdater
{
    public UpdateSupport Support => UpdateSupport.NotInstalled;
    public string? CurrentVersion => null;
    public AvailableUpdate? PendingRestart => null;
    public Task<AvailableUpdate?> CheckAsync(CancellationToken ct) => Task.FromResult<AvailableUpdate?>(null);
    public Task DownloadAsync(AvailableUpdate update, Action<int> progress, CancellationToken ct) =>
        Task.FromException(new NotSupportedException());
    public void ApplyOnExitAndRestart() { }
}
