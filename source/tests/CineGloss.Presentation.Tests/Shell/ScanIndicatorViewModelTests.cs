using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Presentation.Shell;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Shell;

public sealed class ScanIndicatorViewModelTests
{
    [Fact]
    public void Shows_up_to_date_when_nothing_changed()
    {
        var library = new FakeLibrary();
        using var vm = new ScanIndicatorViewModel(library, new ImmediateDispatcher(), new ManualTimerFactory());
        Assert.False(vm.IsVisible);

        library.Publish(new(false, [], 0, 0));

        Assert.True(vm.IsVisible);
        Assert.Equal("媒体库已是最新", vm.Text);
    }

    [Fact]
    public void Joins_added_and_removed()
    {
        var library = new FakeLibrary();
        using var vm = new ScanIndicatorViewModel(library, new ImmediateDispatcher(), new ManualTimerFactory());

        library.Publish(new(false, [], 3, 1));

        Assert.Equal("新增 3 个视频 · 移除 1 个视频", vm.Text);
    }

    [Fact]
    public void Hides_after_four_seconds()
    {
        var library = new FakeLibrary();
        var timers = new ManualTimerFactory();
        using var vm = new ScanIndicatorViewModel(library, new ImmediateDispatcher(), timers);

        library.Publish(new(false, [], 0, 0));
        timers.Advance(TimeSpan.FromSeconds(3));
        Assert.True(vm.IsVisible);
        timers.Advance(TimeSpan.FromSeconds(1));
        Assert.False(vm.IsVisible);
    }

    [Fact]
    public void New_round_cancels_hide()
    {
        var library = new FakeLibrary();
        var timers = new ManualTimerFactory();
        using var vm = new ScanIndicatorViewModel(library, new ImmediateDispatcher(), timers);
        library.Publish(new(false, [], 0, 0));
        timers.Advance(TimeSpan.FromSeconds(3));

        library.Publish(new(true, [], 0, 0));
        timers.Advance(TimeSpan.FromSeconds(2));

        Assert.True(vm.IsVisible);
        Assert.True(vm.IsScanning);
        Assert.Equal("扫描媒体库", vm.Text);
    }

    [Fact]
    public void Folder_rows_use_phase_text()
    {
        var library = new FakeLibrary();
        using var vm = new ScanIndicatorViewModel(library, new ImmediateDispatcher(), new ManualTimerFactory());

        library.Publish(new(true,
        [
            new(1, "A", RootScanPhase.Waiting, 0),
            new(2, "B", RootScanPhase.Scanning, 100),
            new(3, "C", RootScanPhase.Done, 200),
            new(4, "D", RootScanPhase.Offline, 0)
        ], 0, 0));

        Assert.Equal([
            new("folder", "A", "等待扫描"), new("folder", "B", "正在扫描 · 已检查 100 个文件"),
            new("folder", "C", "已完成"), new("folder", "D", "无法访问，下次启动时再试")
        ], vm.Sources);
    }

    [Fact]
    public void Retry_text_can_name_the_next_sync()
    {
        var library = new FakeLibrary();
        using var vm = new ScanIndicatorViewModel(library, new ImmediateDispatcher(), new ManualTimerFactory(), "下次同步时再试");

        library.Publish(new(false, [new(1, "A", RootScanPhase.Offline, 0)], 0, 0)
        {
            Servers = [new(1, "NAS", ServerKind.Jellyfin, SyncPhase.Offline, 0)]
        });

        Assert.Equal(["无法访问，下次同步时再试", "无法连接，下次同步时再试"], vm.Sources.Select(row => row.Status));
    }

    private sealed class FakeLibrary : ILibraryService
    {
        public IReadOnlyList<LibraryRoot> Roots => [];
        public bool IsScanning => ScanStatus.IsScanning;
        public LibraryScanStatus ScanStatus { get; private set; } = LibraryScanStatus.Idle;
        public event EventHandler? ScanStatusChanged;
        public LibraryRoot AddFolder(string path) => throw new NotSupportedException();
        public void RemoveFolder(long rootId) => throw new NotSupportedException();
        public void RescanAll() => throw new NotSupportedException();
        public void SyncServers(IReadOnlyCollection<long>? serverRowIds = null) => throw new NotSupportedException();
        public void Publish(LibraryScanStatus status)
        {
            ScanStatus = status;
            ScanStatusChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
