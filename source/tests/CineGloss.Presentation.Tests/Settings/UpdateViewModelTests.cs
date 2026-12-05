using CineGloss.Core.Abstractions;
using CineGloss.Presentation.Settings;
using CineGloss.Presentation.Tests.Fakes;
using Xunit;

namespace CineGloss.Presentation.Tests.Settings;

public sealed class UpdateViewModelTests
{
    private static MemorySettings ManualUpdates
    {
        get
        {
            var settings = new MemorySettings();
            settings.Update(current => current with { Update = new() { AutoDownload = false } });
            return settings;
        }
    }

    [Fact]
    public async Task Auto_download_starts_after_startup_check()
    {
        var updater = new FakeUpdater { CheckResult = new AvailableUpdate("1.2.3") };
        var vm = new UpdateViewModel(updater, new ImmediateDispatcher(), new ManualDelay(), new MemoryLog(), new MemorySettings(), () => 0);
        var bannerStates = new List<bool>();
        updater.DownloadHandler = (_, progress, _) =>
        {
            progress(45);
            Assert.Equal("正在下载更新… 45%", vm.StatusText);
            return Task.CompletedTask;
        };
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(vm.IsBannerVisible))
                bannerStates.Add(vm.IsBannerVisible);
        };

        await vm.CheckOnStartupAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, updater.DownloadCalls);
        Assert.Equal([false, false, true], bannerStates);
        Assert.Equal("新版本 1.2.3 已下载，下次启动时安装", vm.BannerText);
        Assert.Equal("立即重启", vm.BannerActionText);
    }

    [Fact]
    public async Task Auto_download_failure_hides_banner()
    {
        var updater = new FakeUpdater { CheckResult = new("1.2.3"), DownloadHandler = (_, _, _) => throw new IOException("disk") };
        var vm = new UpdateViewModel(updater, new ImmediateDispatcher(), new ManualDelay(), new MemoryLog(), new MemorySettings(), () => 0);

        await vm.CheckOnStartupAsync(TestContext.Current.CancellationToken);

        Assert.Equal(UpdateStage.DownloadFailed, vm.Stage);
        Assert.False(vm.IsBannerVisible);
        Assert.Equal("下载更新失败，请重试", vm.StatusText);
        Assert.True(vm.CanDownload);
        updater.DownloadHandler = null;
        await vm.DownloadAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, updater.DownloadCalls);
        Assert.True(vm.IsBannerVisible);
    }

    [Fact]
    public async Task Auto_download_off_only_prompts()
    {
        var updater = new FakeUpdater { CheckResult = new("1.2.3") };
        var settings = new MemorySettings();
        var vm = new UpdateViewModel(updater, new ImmediateDispatcher(), new ManualDelay(), new MemoryLog(), settings, () => 0);
        Assert.True(vm.ShowsAutoDownload);
        vm.AutoDownload = false;

        await vm.CheckAsync(TestContext.Current.CancellationToken);

        Assert.False(settings.Current.Update.AutoDownload);
        Assert.Equal(0, updater.DownloadCalls);
        Assert.True(vm.IsBannerVisible);
        Assert.Equal("下载更新", vm.BannerActionText);
    }

    [Fact]
    public async Task Manual_check_also_auto_downloads()
    {
        var updater = new FakeUpdater { CheckResult = new("1.2.3") };
        var vm = new UpdateViewModel(updater, new ImmediateDispatcher(), new ManualDelay(), new MemoryLog(), new MemorySettings(), () => 0);

        await vm.CheckAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, updater.DownloadCalls);
        Assert.Equal(UpdateStage.Downloaded, vm.Stage);
    }

    [Fact]
    public async Task Startup_check_waits_ten_seconds_and_shows_banner()
    {
        var updater = new FakeUpdater { CheckResult = new AvailableUpdate("0.8.0-local.2") };
        var delay = new ManualDelay();
        delay.HoldNext();
        var log = new MemoryLog();
        var vm = new UpdateViewModel(updater, new ImmediateDispatcher(), delay, log, ManualUpdates, () => 0);

        var task = vm.CheckOnStartupAsync(CancellationToken.None);
        Assert.Single(delay.Waits);
        Assert.Equal(TimeSpan.FromSeconds(10), delay.Waits[0]);
        Assert.Equal(0, updater.CheckCalls);

        delay.Release();
        await task;

        Assert.Equal(1, updater.CheckCalls);
        Assert.Equal(UpdateStage.Available, vm.Stage);
        Assert.True(vm.IsBannerVisible);
        Assert.Equal("发现新版本 0.8.0-local.2", vm.BannerText);
        Assert.Equal("下载更新", vm.BannerActionText);
    }

    [Fact]
    public async Task Startup_check_failure_is_silent()
    {
        var updater = new FakeUpdater { CheckException = new HttpRequestException("network") };
        var log = new MemoryLog();
        var vm = new UpdateViewModel(updater, new ImmediateDispatcher(), new ManualDelay(), log, ManualUpdates, () => 0);

        await vm.CheckOnStartupAsync(CancellationToken.None);

        Assert.Equal(UpdateStage.Idle, vm.Stage);
        Assert.False(vm.IsBannerVisible);
        Assert.Equal(string.Empty, vm.StatusText);
        Assert.Contains(log.Entries, e => e.Fields.Contains("update check failed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Manual_check_texts()
    {
        var gate = new TaskCompletionSource<AvailableUpdate?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var updater = new FakeUpdater { CheckTaskFactory = () => gate.Task };
        var vm = new UpdateViewModel(updater, new ImmediateDispatcher(), new ManualDelay(), new MemoryLog(), ManualUpdates, () => 0);

        var pending = vm.CheckAsync(CancellationToken.None);
        Assert.Equal(UpdateStage.Checking, vm.Stage);
        Assert.Equal("正在检查更新…", vm.StatusText);
        Assert.False(vm.CanCheck);

        gate.SetResult(null);
        await pending;
        Assert.Equal(UpdateStage.UpToDate, vm.Stage);
        Assert.Equal("已是最新版本", vm.StatusText);
        Assert.True(vm.CanCheck);

        updater.CheckTaskFactory = null;
        updater.CheckException = new HttpRequestException("offline");
        await vm.CheckAsync(CancellationToken.None);
        Assert.Equal(UpdateStage.CheckFailed, vm.Stage);
        Assert.Equal("检查更新失败，请检查网络后重试", vm.StatusText);
    }

    [Fact]
    public async Task Download_reports_progress_then_downloaded()
    {
        var updater = new FakeUpdater { CheckResult = new AvailableUpdate("0.8.0-local.2") };
        var observedStatus = new List<string>();
        var observedBanner = new List<string>();
        var vm = new UpdateViewModel(updater, new ImmediateDispatcher(), new ManualDelay(), new MemoryLog(), ManualUpdates, () => 0);

        await vm.CheckAsync(CancellationToken.None);
        updater.DownloadHandler = (_, progress, _) =>
        {
            progress(45);
            observedStatus.Add(vm.StatusText);
            observedBanner.Add(vm.BannerText);
            return Task.CompletedTask;
        };

        await vm.DownloadAsync(CancellationToken.None);

        Assert.Contains("正在下载更新… 45%", observedStatus);
        Assert.Contains("正在下载更新… 45%", observedBanner);
        Assert.Equal(UpdateStage.Downloaded, vm.Stage);
        Assert.Equal("新版本 0.8.0-local.2 已下载，下次启动时安装", vm.StatusText);
        Assert.Equal("新版本 0.8.0-local.2 已下载，下次启动时安装", vm.BannerText);
        Assert.Equal("立即重启", vm.BannerActionText);
        Assert.True(vm.CanRestart);
    }

    [Fact]
    public async Task Download_failure_offers_retry()
    {
        var updater = new FakeUpdater
        {
            CheckResult = new AvailableUpdate("0.8.0-local.2"),
            DownloadHandler = (_, _, _) => throw new IOException("disk")
        };
        var vm = new UpdateViewModel(updater, new ImmediateDispatcher(), new ManualDelay(), new MemoryLog(), ManualUpdates, () => 0);
        await vm.CheckAsync(CancellationToken.None);

        await vm.DownloadAsync(CancellationToken.None);

        Assert.Equal(UpdateStage.DownloadFailed, vm.Stage);
        Assert.Equal("下载更新失败，请重试", vm.StatusText);
        Assert.Equal("下载更新失败", vm.BannerText);
        Assert.Equal("重试", vm.BannerActionText);
        Assert.True(vm.CanDownload);
    }

    [Theory]
    [InlineData(UpdateSupport.Portable)]
    [InlineData(UpdateSupport.NotInstalled)]
    public async Task Portable_and_dev_never_check(UpdateSupport support)
    {
        var updater = new FakeUpdater { Support = support };
        var delay = new ManualDelay();
        var vm = new UpdateViewModel(updater, new ImmediateDispatcher(), delay, new MemoryLog(), ManualUpdates, () => 0);

        Assert.Equal(UpdateStage.Unsupported, vm.Stage);
        Assert.False(vm.CanCheck);
        Assert.False(vm.ShowsAutoDownload);

        await vm.CheckOnStartupAsync(CancellationToken.None);
        await vm.CheckAsync(CancellationToken.None);

        Assert.Equal(0, updater.CheckCalls);
        Assert.Empty(delay.Waits);
    }

    [Fact]
    public async Task Dismissed_banner_stays_hidden_but_status_remains()
    {
        var updater = new FakeUpdater { CheckResult = new AvailableUpdate("0.8.0-local.2") };
        var vm = new UpdateViewModel(updater, new ImmediateDispatcher(), new ManualDelay(), new MemoryLog(), ManualUpdates, () => 0);

        await vm.CheckAsync(CancellationToken.None);
        Assert.True(vm.IsBannerVisible);

        vm.DismissBanner();
        Assert.False(vm.IsBannerVisible);

        await vm.DownloadAsync(CancellationToken.None);
        Assert.False(vm.IsBannerVisible);
        Assert.Equal("新版本 0.8.0-local.2 已下载，下次启动时安装", vm.StatusText);
    }

    [Fact]
    public void Restart_confirmation_when_translations_active()
    {
        var active = 2;
        var updater = new FakeUpdater { PendingRestart = new AvailableUpdate("0.8.0-local.2") };
        var vm = new UpdateViewModel(updater, new ImmediateDispatcher(), new ManualDelay(), new MemoryLog(), ManualUpdates, () => active);

        Assert.Equal("有 2 个视频正在翻译。重启会停止翻译，已完成的批次已保存。", vm.RestartConfirmation);
        active = 0;
        Assert.Null(vm.RestartConfirmation);

        var restarted = 0;
        vm.RestartRequested += (_, _) => restarted++;
        vm.Restart();
        Assert.Equal(1, updater.ApplyCalls);
        Assert.Equal(1, restarted);
    }

    [Fact]
    public void Pending_restart_on_launch_shows_downloaded()
    {
        var updater = new FakeUpdater { PendingRestart = new AvailableUpdate("0.8.0-local.2") };
        var vm = new UpdateViewModel(updater, new ImmediateDispatcher(), new ManualDelay(), new MemoryLog(), ManualUpdates, () => 0);

        Assert.Equal(UpdateStage.Downloaded, vm.Stage);
        Assert.True(vm.CanRestart);
        Assert.Equal("新版本 0.8.0-local.2 已下载，下次启动时安装", vm.StatusText);
    }

    internal sealed class FakeUpdater : IAppUpdater
    {
        public UpdateSupport Support { get; set; } = UpdateSupport.Installed;
        public string? CurrentVersion { get; set; } = "0.8.0-local.1";
        public AvailableUpdate? PendingRestart { get; set; }
        public AvailableUpdate? CheckResult { get; set; }
        public Exception? CheckException { get; set; }
        public Func<Task<AvailableUpdate?>>? CheckTaskFactory { get; set; }
        public Func<AvailableUpdate, Action<int>, CancellationToken, Task>? DownloadHandler { get; set; }
        public int CheckCalls { get; private set; }
        public int DownloadCalls { get; private set; }
        public int ApplyCalls { get; private set; }

        public Task<AvailableUpdate?> CheckAsync(CancellationToken ct)
        {
            CheckCalls++;
            if (CheckTaskFactory is not null)
                return CheckTaskFactory();
            if (CheckException is not null)
                return Task.FromException<AvailableUpdate?>(CheckException);
            return Task.FromResult(CheckResult);
        }

        public Task DownloadAsync(AvailableUpdate update, Action<int> progress, CancellationToken ct)
        {
            DownloadCalls++;
            return DownloadHandler is not null ? DownloadHandler(update, progress, ct) : Task.CompletedTask;
        }

        public void ApplyOnExitAndRestart() => ApplyCalls++;
    }
}
