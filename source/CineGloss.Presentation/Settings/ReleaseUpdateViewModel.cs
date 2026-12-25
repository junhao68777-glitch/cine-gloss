using System.Diagnostics;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Updates;
using CineGloss.Presentation.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Settings;

public enum ReleaseUpdateStage
{
    Idle,
    Checking,
    UpToDate,
    Available,
    Failed
}

/// <summary>
/// Update notice for a build that cannot install updates itself: it only finds the new version and
/// hands its download address to the browser.
/// </summary>
public sealed class ReleaseUpdateViewModel : ObservableObject
{
    private const string DevelopmentVersion = "0.0.0-dev";

    private readonly string currentVersion;
    private readonly IReleaseFeed feed;
    private readonly IUiDispatcher dispatcher;
    private readonly IDelay delay;
    private readonly IAppLog log;
    private readonly object gate = new();

    private Task<AndroidRelease?>? request;
    private AndroidRelease? available;
    private ReleaseUpdateStage stage;
    private bool bannerDismissed;
    private int startupStarted;

    public ReleaseUpdateViewModel(string currentVersion, IReleaseFeed feed, IUiDispatcher dispatcher, IDelay delay, IAppLog log)
    {
        this.currentVersion = currentVersion;
        this.feed = feed;
        this.dispatcher = dispatcher;
        this.delay = delay;
        this.log = log;
    }

    public ReleaseUpdateStage Stage => stage;

    public string Title => stage == ReleaseUpdateStage.Available ? $"发现新版本 {available!.Version}" : "检查更新";

    public string? Description => stage switch
    {
        ReleaseUpdateStage.Checking => "正在检查更新…",
        ReleaseUpdateStage.UpToDate => "已是最新版本",
        ReleaseUpdateStage.Available => "用浏览器下载安装包，下载后点开安装。设置、译文和观看记录都会保留。",
        ReleaseUpdateStage.Failed => "检查更新失败，请检查网络后重试",
        _ => null
    };

    public string? DownloadUrl => stage == ReleaseUpdateStage.Available ? available!.DownloadUrl : null;

    public bool IsBannerVisible => !bannerDismissed && stage == ReleaseUpdateStage.Available;

    /// <summary>Checks once per process, a while after launch, and says nothing when that fails.</summary>
    public async Task CheckOnStartupAsync(CancellationToken ct)
    {
        if (currentVersion == DevelopmentVersion || Interlocked.Exchange(ref startupStarted, 1) != 0)
            return;

        try
        {
            await delay.DelayAsync(TimeSpan.FromSeconds(10), ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        // A check the user has already finished makes this one redundant.
        if (stage is ReleaseUpdateStage.Idle or ReleaseUpdateStage.Checking)
            await CheckQuietlyAsync(ct).ConfigureAwait(false);
    }

    /// <summary>Checks now; a failure leaves what is shown as it was.</summary>
    public Task CheckQuietlyAsync(CancellationToken ct) => CheckCoreAsync(manual: false, ct);

    public Task CheckAsync(CancellationToken ct)
    {
        PostUpdate(() => stage = ReleaseUpdateStage.Checking);
        return CheckCoreAsync(manual: true, ct);
    }

    public void DismissBanner()
    {
        if (bannerDismissed)
            return;
        bannerDismissed = true;
        NotifyAll();
    }

    private async Task CheckCoreAsync(bool manual, CancellationToken ct)
    {
        try
        {
            var found = await RequestAsync().WaitAsync(ct).ConfigureAwait(false);
            PostUpdate(() =>
            {
                available = found;
                stage = found is null ? ReleaseUpdateStage.UpToDate : ReleaseUpdateStage.Available;
            });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            if (manual)
                PostUpdate(() => stage = ReleaseUpdateStage.Idle);
        }
        catch
        {
            if (manual)
                PostUpdate(() => stage = ReleaseUpdateStage.Failed);
        }
    }

    // The startup check and a manual one share the request that is already under way.
    private Task<AndroidRelease?> RequestAsync()
    {
        lock (gate)
        {
            if (request is null || request.IsCompleted)
                request = LoadAsync();
            return request;
        }
    }

    private async Task<AndroidRelease?> LoadAsync()
    {
        var watch = Stopwatch.StartNew();
        var outcome = "failed";
        try
        {
            var releases = await feed.GetAsync(CancellationToken.None).ConfigureAwait(false);
            var found = AndroidReleaseSelector.FindNewer(currentVersion, releases);
            outcome = found is null ? "none" : "ok";
            return found;
        }
        finally
        {
            log.Write("update", FormattableString.Invariant($"update check {outcome} {watch.ElapsedMilliseconds}"));
        }
    }

    private void PostUpdate(Action mutate) =>
        dispatcher.Post(() =>
        {
            mutate();
            NotifyAll();
        });

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(Stage));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(DownloadUrl));
        OnPropertyChanged(nameof(IsBannerVisible));
    }
}
