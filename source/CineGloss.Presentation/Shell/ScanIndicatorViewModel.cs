using CineGloss.Core.Library;
using CineGloss.Presentation.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using ITimer = CineGloss.Presentation.Threading.ITimer;

namespace CineGloss.Presentation.Shell;

public sealed record ScanSourceRow(string Icon, string Label, string Status);

public sealed partial class ScanIndicatorViewModel : ObservableObject, IDisposable
{
    private readonly ILibraryService library;
    private readonly IUiDispatcher dispatcher;
    private readonly ITimer hideTimer;
    private readonly string retryText;
    private LibraryScanStatus? shown;
    private bool disposed;

    [ObservableProperty] public partial bool IsVisible { get; private set; }
    [ObservableProperty] public partial bool IsScanning { get; private set; }
    [ObservableProperty] public partial string Text { get; private set; } = "";
    [ObservableProperty] public partial IReadOnlyList<ScanSourceRow> Sources { get; private set; } = [];

    public ScanIndicatorViewModel(ILibraryService library, IUiDispatcher dispatcher, ITimerFactory timers,
        string retryText = "下次启动时再试")
    {
        this.retryText = retryText;
        this.library = library;
        this.dispatcher = dispatcher;
        hideTimer = timers.Create(TimeSpan.FromSeconds(4), repeating: false);
        hideTimer.Tick += OnHide;
        library.ScanStatusChanged += OnScanStatusChanged;
        Refresh();
    }

    private void OnScanStatusChanged(object? sender, EventArgs e) => dispatcher.Post(Refresh);

    private void Refresh()
    {
        var status = library.ScanStatus;
        if (disposed || ReferenceEquals(status, shown))
            return;
        shown = status;
        hideTimer.Stop();
        IsScanning = status.IsScanning;
        Sources = status.Roots.Select(folder => new ScanSourceRow("folder", FormatRootLabel(folder.Path), FolderStatusText(folder, retryText)))
            .Concat(status.Servers.Select(server => new ScanSourceRow("server", $"{server.Name} · {server.Kind}", server.Phase switch
            {
                SyncPhase.Waiting => "等待同步",
                SyncPhase.Syncing => $"正在同步 · 已读取 {server.ReadItems} 部",
                SyncPhase.Offline or SyncPhase.Expired => $"无法连接，{retryText}",
                _ => "已完成"
            }))).ToArray();
        if (ReferenceEquals(status, LibraryScanStatus.Idle))
            return;

        Text = status.IsScanning ? "扫描媒体库" : ResultText(status.Added, status.Missing);
        IsVisible = true;
        if (!status.IsScanning)
            hideTimer.Start();
    }

    private void OnHide(object? sender, EventArgs e)
    {
        if (!library.ScanStatus.IsScanning)
            IsVisible = false;
    }

    private static string FormatRootLabel(string path)
    {
        if (!LocalFilePath.TryParse(path, out _, out var name))
            return path;
        var slash = name.IndexOf('/');
        return slash > 0 ? name[..slash] : name;
    }

    internal static string FolderStatusText(RootScanState folder, string retryText = "下次启动时再试") => folder.Phase switch
    {
        RootScanPhase.Waiting => "等待扫描",
        RootScanPhase.Scanning => $"正在扫描 · 已检查 {folder.CheckedFiles} 个文件",
        RootScanPhase.Offline => $"无法访问，{retryText}",
        _ => "已完成"
    };

    private static string ResultText(int added, int missing)
    {
        var parts = new List<string>(2);
        if (added > 0)
            parts.Add($"新增 {added} 个视频");
        if (missing > 0)
            parts.Add($"移除 {missing} 个视频");
        return parts.Count == 0 ? "媒体库已是最新" : string.Join(" · ", parts);
    }

    public void Dispose()
    {
        disposed = true;
        library.ScanStatusChanged -= OnScanStatusChanged;
        hideTimer.Tick -= OnHide;
        hideTimer.Dispose();
    }
}
