using CineGloss.Core.Abstractions;
using CineGloss.Core.Updates;
using CineGloss.Presentation.Settings;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Settings;

public sealed class ReleaseUpdateViewModelTests
{
    [Fact]
    public async Task Startup_failure_is_silent()
    {
        var feed = new FakeFeed { Error = new HttpRequestException("offline") };
        var log = new MemoryLog();
        var vm = Create(feed, log: log);

        await vm.CheckOnStartupAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ReleaseUpdateStage.Idle, vm.Stage);
        Assert.Null(vm.Description);
        Assert.StartsWith("update check failed ", Assert.Single(log.Entries).Fields, StringComparison.Ordinal);

        await vm.CheckAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ReleaseUpdateStage.Failed, vm.Stage);
        Assert.Equal("检查更新", vm.Title);
        Assert.Equal("检查更新失败，请检查网络后重试", vm.Description);
    }

    [Fact]
    public async Task Dismiss_hides_banner_but_keeps_available()
    {
        var vm = Create(new FakeFeed { Version = "1.1.0" });
        await vm.CheckOnStartupAsync(TestContext.Current.CancellationToken);
        Assert.True(vm.IsBannerVisible);
        Assert.Equal("发现新版本 1.1.0", vm.Title);
        Assert.Equal("用浏览器下载安装包，下载后点开安装。设置、译文和观看记录都会保留。", vm.Description);

        vm.DismissBanner();

        Assert.False(vm.IsBannerVisible);
        Assert.Equal(ReleaseUpdateStage.Available, vm.Stage);
        Assert.EndsWith("/CineGloss-android-1.1.0.apk", vm.DownloadUrl, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Manual_check_joins_startup_check()
    {
        var feed = new FakeFeed { Hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) };
        var vm = Create(feed);
        var startup = vm.CheckOnStartupAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ReleaseUpdateStage.Idle, vm.Stage);

        var manual = vm.CheckAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ReleaseUpdateStage.Checking, vm.Stage);
        Assert.Equal("正在检查更新…", vm.Description);
        feed.Hold.SetResult();
        await Task.WhenAll(startup, manual);
        Assert.Equal(ReleaseUpdateStage.UpToDate, vm.Stage);
        Assert.Equal("已是最新版本", vm.Description);
        Assert.Equal(1, feed.Calls);
    }

    [Fact]
    public async Task Startup_runs_once()
    {
        var feed = new FakeFeed();
        var delay = new ManualDelay();
        var vm = Create(feed, delay: delay);

        await vm.CheckOnStartupAsync(TestContext.Current.CancellationToken);
        await vm.CheckOnStartupAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, feed.Calls);
        Assert.Equal(TimeSpan.FromSeconds(10), Assert.Single(delay.Waits));

        var developmentFeed = new FakeFeed();
        await Create(developmentFeed, "0.0.0-dev").CheckOnStartupAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, developmentFeed.Calls);
    }

    private static ReleaseUpdateViewModel Create(FakeFeed feed, string version = "1.0.0", ManualDelay? delay = null,
        MemoryLog? log = null) =>
        new(version, feed, new ImmediateDispatcher(), delay ?? new ManualDelay(), log ?? new MemoryLog());

    private sealed class FakeFeed : IReleaseFeed
    {
        public string? Version { get; init; }
        public Exception? Error { get; init; }
        public TaskCompletionSource? Hold { get; init; }
        public int Calls { get; private set; }

        public async Task<IReadOnlyList<ReleaseInfo>> GetAsync(CancellationToken ct)
        {
            Calls++;
            if (Hold is not null)
                await Hold.Task;
            if (Error is not null)
                throw Error;
            if (Version is null)
                return [];
            var name = $"CineGloss-android-{Version}.apk";
            var url = $"https://github.com/junhao68777-glitch/cine-gloss/releases/download/android-v{Version}/{name}";
            return [new ReleaseInfo($"android-v{Version}", IsDraft: false, IsPrerelease: false, [new ReleaseAsset(name, url)])];
        }
    }
}
