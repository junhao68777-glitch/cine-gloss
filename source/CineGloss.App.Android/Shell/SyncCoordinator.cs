using CineGloss.App.Android.LocalFiles;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Threading;

namespace CineGloss.App.Android.Shell;

internal sealed class SyncCoordinator : IDisposable
{
    private readonly ILibraryService library;
    private readonly ILibraryRepository repository;
    private readonly LocalGrantStates grantStates;
    private readonly LocalMediaActions localActions;
    private readonly IClock clock;
    private readonly IUiDispatcher dispatcher;
    private bool wasScanning;
    private bool disposed;
    private DateTimeOffset? lastCompleted;
    private HashSet<long> previousTitles = [];

    public SyncCoordinator(ILibraryService library, ILibraryRepository repository, LocalGrantStates grantStates,
        LocalMediaActions localActions, IClock clock, IUiDispatcher dispatcher)
    {
        this.library = library;
        this.repository = repository;
        this.grantStates = grantStates;
        this.localActions = localActions;
        this.clock = clock;
        this.dispatcher = dispatcher;
        wasScanning = library.IsScanning;
        library.ScanStatusChanged += OnScanChanged;
    }

    public LibraryScanStatus Status => library.ScanStatus;
    public event EventHandler? StateChanged;
    public event EventHandler<string>? Completed;

    public void OnForeground()
    {
        _ = grantStates.RefreshAsync();
        if (ForegroundSyncPolicy.ShouldSync(lastCompleted, clock.UtcNow, library.IsScanning))
            library.RescanAll();
    }

    public void Refresh()
    {
        if (!library.IsScanning)
            library.RescanAll();
    }

    internal void AgeLastCompleted(TimeSpan age) => lastCompleted = clock.UtcNow - age;

    private void OnScanChanged(object? sender, EventArgs e)
    {
        var snapshot = library.ScanStatus;
        dispatcher.Post(() => Apply(snapshot));
    }

    private void Apply(LibraryScanStatus status)
    {
        if (disposed)
            return;
        var completed = wasScanning && !status.IsScanning;
        if (wasScanning != status.IsScanning)
        {
            wasScanning = status.IsScanning;
            if (wasScanning)
                previousTitles = TitleIds().ToHashSet();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
        if (!completed)
            return;

        lastCompleted = clock.UtcNow;
        _ = Task.Run(() =>
        {
            localActions.ReleaseUnusedFileGrants();
            return grantStates.RefreshAsync();
        });
        var unavailable = status.Servers.FirstOrDefault(server => server.Phase is SyncPhase.Offline or SyncPhase.Expired);
        var added = TitleIds().Count(id => !previousTitles.Contains(id));
        var text = unavailable is not null
            ? $"连不上“{unavailable.Name}”，显示上次同步的资料"
            : added > 0 ? $"已同步 · 新增 {added} 部" : "已同步";
        Completed?.Invoke(this, text);
    }

    private IEnumerable<long> TitleIds() => repository.ListTitles(MediaKind.Movie)
        .Concat(repository.ListTitles(MediaKind.Tv)).Select(title => title.Id);

    public void Dispose()
    {
        disposed = true;
        library.ScanStatusChanged -= OnScanChanged;
    }
}
