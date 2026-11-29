using CineGloss.Core.Library;
using CineGloss.Presentation.Settings;
using CineGloss.Presentation.Threading;
using Xunit;

namespace CineGloss.Presentation.Tests.Settings;

public sealed class LibrarySettingsViewModelTests
{
    private static readonly TimeZoneInfo UtcPlus8 = TimeZoneInfo.CreateCustomTimeZone("UTC+8", TimeSpan.FromHours(8), "UTC+8", "UTC+8");

    [Fact]
    public void Folder_detail_shows_count_and_last_scan()
    {
        var utc = new DateTimeOffset(2026, 11, 29, 13, 5, 0, TimeSpan.Zero);
        var service = new FakeLibraryService([new LibraryRoot(1, @"D:\Movies", 6, utc)]);
        using var vm = new LibrarySettingsViewModel(service, new LibraryChanges(), new ImmediateDispatcher(), _ => true, UtcPlus8);

        var folder = Assert.Single(vm.Folders);
        Assert.Equal("6 个视频 · 上次扫描 2026-11-29 21:05", folder.Detail);
    }

    [Fact]
    public void Never_scanned_folder_says_not_scanned()
    {
        var service = new FakeLibraryService([new LibraryRoot(1, @"D:\Movies", 0, null)]);
        using var vm = new LibrarySettingsViewModel(service, new LibraryChanges(), new ImmediateDispatcher(), _ => true, UtcPlus8);

        var folder = Assert.Single(vm.Folders);
        Assert.Equal("0 个视频 · 尚未扫描", folder.Detail);
    }

    [Fact]
    public void Offline_folder_is_labelled()
    {
        var utc = new DateTimeOffset(2026, 11, 29, 13, 5, 0, TimeSpan.Zero);
        var service = new FakeLibraryService([new LibraryRoot(1, @"Z:\Offline", 3, utc)]);
        using var vm = new LibrarySettingsViewModel(service, new LibraryChanges(), new ImmediateDispatcher(), _ => false, UtcPlus8);

        var folder = Assert.Single(vm.Folders);
        Assert.StartsWith("离线 · ", folder.Detail);
    }

    [Fact]
    public void Changes_reload_folders()
    {
        var service = new FakeLibraryService([]);
        var changes = new LibraryChanges();
        var dispatcher = new RecordingDispatcher();
        using var vm = new LibrarySettingsViewModel(service, changes, dispatcher, _ => true, UtcPlus8);
        Assert.Empty(vm.Folders);

        service.SetRoots([new LibraryRoot(1, @"D:\Movies", 2, null)]);
        service.SetScanning(true);
        changes.Notify();

        Assert.Equal(1, dispatcher.PostedCount);
        Assert.Single(vm.Folders);
        Assert.True(vm.IsScanning);
        Assert.Equal("正在扫描…", vm.ScanText);
    }

    private sealed class FakeLibraryService(IReadOnlyList<LibraryRoot> roots) : ILibraryService
    {
        private IReadOnlyList<LibraryRoot> current = roots;
        private bool scanning;

        public IReadOnlyList<LibraryRoot> Roots => current;
        public bool IsScanning => scanning;

        public void SetRoots(IReadOnlyList<LibraryRoot> next) => current = next;
        public void SetScanning(bool value) => scanning = value;

        public LibraryRoot AddFolder(string path) => new(1, path, 0, null);
        public void RemoveFolder(long rootId) { }
        public void RescanAll() { }
    }

    private sealed class ImmediateDispatcher : IUiDispatcher
    {
        public void Post(Action action) => action();
    }

    private sealed class RecordingDispatcher : IUiDispatcher
    {
        public int PostedCount { get; private set; }
        public void Post(Action action)
        {
            PostedCount++;
            action();
        }
    }
}
