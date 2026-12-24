using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Presentation.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Settings;

public sealed record LocalFolderRow(long RootId, long GrantId, string Name, string Detail, bool IsUnavailable);

public sealed class LocalFolderListViewModel : ObservableObject, IDisposable
{
    private readonly ILibraryService library;
    private readonly ILocalGrantStore grants;
    private readonly LibraryChanges changes;
    private readonly IUiDispatcher dispatcher;
    private readonly Func<long, bool> isGrantAccessible;
    private readonly TimeZoneInfo timeZone;

    private IReadOnlyList<LocalFolderRow> rows = [];
    private bool disposed;

    public LocalFolderListViewModel(
        ILibraryService library,
        ILocalGrantStore grants,
        LibraryChanges changes,
        IUiDispatcher dispatcher,
        Func<long, bool> isGrantAccessible,
        TimeZoneInfo timeZone)
    {
        this.library = library;
        this.grants = grants;
        this.changes = changes;
        this.dispatcher = dispatcher;
        this.isGrantAccessible = isGrantAccessible;
        this.timeZone = timeZone;
        this.changes.Changed += OnChanged;
        this.library.ScanStatusChanged += OnChanged;
        Reload();
    }

    public IReadOnlyList<LocalFolderRow> Rows
    {
        get => rows;
        private set => SetProperty(ref rows, value);
    }

    public void Reload()
    {
        if (disposed)
            return;

        var status = library.ScanStatus;
        var grantsById = grants.List().ToDictionary(g => g.Id);
        var list = new List<LocalFolderRow>();

        foreach (var root in library.Roots)
        {
            if (!LocalFilePath.TryParse(root.Path, out var grantId, out var fallbackName))
                continue;

            var slash = fallbackName.IndexOf('/');
            var folderFallback = slash > 0 ? fallbackName[..slash] : fallbackName;
            var grant = grantsById.GetValueOrDefault(grantId);
            var name = grant?.DisplayName ?? folderFallback;
            var state = status.Roots.FirstOrDefault(s => s.RootId == root.Id);
            var accessible = grant is not null && !string.IsNullOrEmpty(grant.SystemUri) && isGrantAccessible(grantId);
            var unavailable = !accessible || state?.Phase == RootScanPhase.Offline;

            string detail;
            if (state?.Phase is RootScanPhase.Waiting or RootScanPhase.Scanning)
                detail = LibrarySettingsViewModel.FormatDetail(root, state, accessible: true, timeZone, "部");
            else if (unavailable)
                detail = $"{root.ItemCount} 部 · 无法访问";
            else
                detail = LibrarySettingsViewModel.FormatDetail(root, state, accessible: true, timeZone, "部");

            list.Add(new LocalFolderRow(root.Id, grantId, name, detail, unavailable));
        }

        if (!Rows.SequenceEqual(list))
            Rows = list;
    }

    private void OnChanged(object? sender, EventArgs e) => dispatcher.Post(Reload);

    public void Dispose()
    {
        disposed = true;
        changes.Changed -= OnChanged;
        library.ScanStatusChanged -= OnChanged;
    }
}
