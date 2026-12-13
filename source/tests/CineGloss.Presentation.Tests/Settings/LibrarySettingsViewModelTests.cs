using CineGloss.Core.Abstractions;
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
        using var vm = Create(service);

        var folder = Assert.Single(vm.Folders);
        Assert.Equal("6 个视频 · 上次扫描 2026-11-29 21:05", folder.Detail);
    }

    [Fact]
    public void Never_scanned_folder_says_not_scanned()
    {
        var service = new FakeLibraryService([new LibraryRoot(1, @"D:\Movies", 0, null)]);
        using var vm = Create(service);

        var folder = Assert.Single(vm.Folders);
        Assert.Equal("0 个视频 · 尚未扫描", folder.Detail);
    }

    [Fact]
    public void Offline_folder_is_labelled()
    {
        var utc = new DateTimeOffset(2026, 11, 29, 13, 5, 0, TimeSpan.Zero);
        var service = new FakeLibraryService([new LibraryRoot(1, @"Z:\Offline", 3, utc)]);
        using var vm = Create(service, directoryExists: _ => false);

        var folder = Assert.Single(vm.Folders);
        Assert.StartsWith("离线 · ", folder.Detail);
    }

    [Fact]
    public void Changes_reload_folders()
    {
        var service = new FakeLibraryService([]);
        var changes = new LibraryChanges();
        var dispatcher = new RecordingDispatcher();
        using var vm = Create(service, changes: changes, dispatcher: dispatcher);
        Assert.Empty(vm.Folders);

        service.SetRoots([new LibraryRoot(1, @"D:\Movies", 2, null)]);
        service.SetScanning(true);
        changes.Notify();

        Assert.Equal(1, dispatcher.PostedCount);
        Assert.Single(vm.Folders);
        Assert.True(vm.IsScanning);
        Assert.Equal("正在扫描…", vm.ScanText);
    }

    [Fact]
    public void Folder_row_shows_scan_progress()
    {
        const string path = @"D:\Movies";
        var service = new FakeLibraryService([new LibraryRoot(1, path, 6, null)]);
        using var vm = Create(service);

        service.Publish(new(true, [new(1, path, RootScanPhase.Scanning, 200)], 0, 0));
        Assert.True(vm.IsScanning);
        Assert.Equal("6 个视频 · 正在扫描 · 已检查 200 个文件", Assert.Single(vm.Folders).Detail);
        service.Publish(new(false, [new(1, path, RootScanPhase.Offline, 0)], 0, 0));
        Assert.False(vm.IsScanning);
        Assert.Equal("6 个视频 · 无法访问", Assert.Single(vm.Folders).Detail);
    }

    [Fact]
    public void Saving_key_marks_configured_and_requeues()
    {
        var secrets = new MemorySecretStore();
        var metadata = new FakeMetadataService();
        using var vm = Create(new FakeLibraryService([]), secrets: secrets, metadata: metadata);

        vm.SaveKey("  abc  ");

        Assert.True(vm.HasKey);
        Assert.Equal("abc", secrets.Read(MetadataSecrets.TmdbKey));
        Assert.Equal(1, metadata.KeyChangedCalls);
    }

    [Fact]
    public void Clearing_key_deletes_secret()
    {
        var secrets = new MemorySecretStore();
        secrets.Write(MetadataSecrets.TmdbKey, "abc");
        using var vm = Create(new FakeLibraryService([]), secrets: secrets);

        vm.ClearKey();

        Assert.False(vm.HasKey);
        Assert.Null(secrets.Read(MetadataSecrets.TmdbKey));
    }

    [Fact]
    public void Blank_key_is_not_saved()
    {
        var secrets = new MemorySecretStore();
        var metadata = new FakeMetadataService();
        using var vm = Create(new FakeLibraryService([]), secrets: secrets, metadata: metadata);

        vm.SaveKey("   ");

        Assert.False(vm.HasKey);
        Assert.Null(secrets.Read(MetadataSecrets.TmdbKey));
        Assert.Equal(0, metadata.KeyChangedCalls);
    }

    private static LibrarySettingsViewModel Create(
        ILibraryService service,
        LibraryChanges? changes = null,
        IUiDispatcher? dispatcher = null,
        Func<string, bool>? directoryExists = null,
        ISecretStore? secrets = null,
        IMetadataService? metadata = null) =>
        new(service, changes ?? new LibraryChanges(), dispatcher ?? new ImmediateDispatcher(),
            directoryExists ?? (_ => true), UtcPlus8, secrets ?? new MemorySecretStore(), metadata ?? new FakeMetadataService());

    private sealed class FakeLibraryService(IReadOnlyList<LibraryRoot> roots) : ILibraryService
    {
        private IReadOnlyList<LibraryRoot> current = roots;
        public IReadOnlyList<LibraryRoot> Roots => current;
        public bool IsScanning => ScanStatus.IsScanning;
        public LibraryScanStatus ScanStatus { get; private set; } = LibraryScanStatus.Idle;
        public event EventHandler? ScanStatusChanged;

        public void SetRoots(IReadOnlyList<LibraryRoot> next) => current = next;
        public void SetScanning(bool value) => ScanStatus = ScanStatus with { IsScanning = value };
        public void Publish(LibraryScanStatus status)
        {
            ScanStatus = status;
            ScanStatusChanged?.Invoke(this, EventArgs.Empty);
        }

        public LibraryRoot AddFolder(string path) => new(1, path, 0, null);
        public void RemoveFolder(long rootId) { }
        public void RescanAll() { }
        public void SyncServers(IReadOnlyCollection<long>? serverRowIds = null) { }
    }

    private sealed class FakeMetadataService : IMetadataService
    {
        public int KeyChangedCalls { get; private set; }
        public bool IsConfigured => true;
        public Task<IReadOnlyList<MetadataCandidate>> SearchCandidatesAsync(MediaKind kind, string query, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<MetadataCandidate>>([]);
        public Task RematchAsync(long titleId, MetadataCandidate candidate, CancellationToken ct) => Task.CompletedTask;
        public void KeyChanged() => KeyChangedCalls++;
        public Task<string> TestConnectionAsync(CancellationToken ct) => Task.FromResult("连接成功");
    }

    private sealed class MemorySecretStore : ISecretStore
    {
        private readonly Dictionary<string, string> store = [];
        public string? Read(string key) => store.TryGetValue(key, out var val) ? val : null;
        public void Write(string key, string secret) => store[key] = secret;
        public void Delete(string key) => store.Remove(key);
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
