using System.Globalization;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Presentation.Shell;
using CineGloss.Presentation.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Settings;

public sealed record LibraryFolderItem(long Id, string Path, string Detail);

public sealed class LibrarySettingsViewModel : ObservableObject, IDisposable
{
    private readonly ILibraryService library;
    private readonly LibraryChanges changes;
    private readonly IUiDispatcher dispatcher;
    private readonly Func<string, bool> directoryExists;
    private readonly TimeZoneInfo timeZone;
    private readonly IMetadataService metadata;
    private readonly TmdbSettingsViewModel tmdb;

    private IReadOnlyList<LibraryFolderItem> folders = [];
    private IReadOnlyList<LibraryRoot> roots = [];
    private bool isScanning;
    private bool disposed;

    public LibrarySettingsViewModel(
        ILibraryService library,
        LibraryChanges changes,
        IUiDispatcher dispatcher,
        Func<string, bool> directoryExists,
        TimeZoneInfo timeZone,
        ISecretStore secrets,
        IMetadataService metadata)
    {
        this.library = library;
        this.changes = changes;
        this.dispatcher = dispatcher;
        this.directoryExists = directoryExists;
        this.timeZone = timeZone;
        this.metadata = metadata;
        tmdb = new TmdbSettingsViewModel(secrets, metadata);
        tmdb.PropertyChanged += OnTmdbPropertyChanged;
        this.changes.Changed += OnLibraryChanged;
        library.ScanStatusChanged += OnScanStatusChanged;
        Reload();
    }

    public IReadOnlyList<LibraryFolderItem> Folders
    {
        get => folders;
        private set => SetProperty(ref folders, value);
    }

    public bool IsScanning
    {
        get => isScanning;
        private set
        {
            if (SetProperty(ref isScanning, value))
                OnPropertyChanged(nameof(ScanText));
        }
    }

    public string ScanText => IsScanning ? "正在扫描…" : string.Empty;

    public bool HasKey => tmdb.HasKey;

    public string KeyStatusText => tmdb.KeyStatusText;

    public void SaveKey(string key) => tmdb.SaveKey(key);

    public void ClearKey() => tmdb.ClearKey();

    public Task<string> TestConnectionAsync(CancellationToken ct = default) =>
        metadata.TestConnectionAsync(ct);

    private void OnTmdbPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TmdbSettingsViewModel.HasKey) or nameof(TmdbSettingsViewModel.KeyStatusText))
            OnPropertyChanged(e.PropertyName);
    }

    public void Add(string path) => library.AddFolder(path);

    public void Remove(long rootId) => library.RemoveFolder(rootId);

    public void RescanAll() => library.RescanAll();

    public void Reload()
    {
        if (disposed)
            return;
        roots = library.Roots;
        RefreshScanStatus();
    }

    private void RefreshScanStatus()
    {
        if (disposed)
            return;
        var status = library.ScanStatus;
        var items = roots
            .Select(root => new LibraryFolderItem(root.Id, root.Path, FormatDetail(root, status.Roots.FirstOrDefault(state => state.RootId == root.Id))))
            .ToArray();
        if (!Folders.SequenceEqual(items))
            Folders = items;
        IsScanning = status.IsScanning;
    }

    private string FormatDetail(LibraryRoot root, RootScanState? state) =>
        FormatDetail(root, state, directoryExists(root.Path), timeZone);

    internal static string FormatDetail(LibraryRoot root, RootScanState? state, bool accessible, TimeZoneInfo timeZone, string unit = "个视频")
    {
        if (state?.Phase is RootScanPhase.Waiting or RootScanPhase.Scanning)
            return $"{root.ItemCount} {unit} · {ScanIndicatorViewModel.FolderStatusText(state)}";
        if (state?.Phase == RootScanPhase.Offline)
            return $"{root.ItemCount} {unit} · 无法访问";
        var prefix = accessible ? string.Empty : "离线 · ";
        if (root.LastScanUtc is { } lastScan)
        {
            var local = TimeZoneInfo.ConvertTime(lastScan, timeZone);
            return string.Create(CultureInfo.InvariantCulture,
                $"{prefix}{root.ItemCount} {unit} · 上次扫描 {local:yyyy-MM-dd HH:mm}");
        }
        return string.Create(CultureInfo.InvariantCulture, $"{prefix}{root.ItemCount} {unit} · 尚未扫描");
    }

    private void OnLibraryChanged(object? sender, EventArgs e) => dispatcher.Post(Reload);

    private void OnScanStatusChanged(object? sender, EventArgs e) => dispatcher.Post(RefreshScanStatus);

    public void Dispose()
    {
        disposed = true;
        tmdb.PropertyChanged -= OnTmdbPropertyChanged;
        changes.Changed -= OnLibraryChanged;
        library.ScanStatusChanged -= OnScanStatusChanged;
    }
}
