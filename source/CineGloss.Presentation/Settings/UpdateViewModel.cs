using System.Diagnostics;
using System.Globalization;
using CineGloss.Core.Abstractions;
using CineGloss.Presentation.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Settings;

public enum UpdateStage
{
    Unsupported,
    Idle,
    Checking,
    UpToDate,
    Available,
    Downloading,
    Downloaded,
    CheckFailed,
    DownloadFailed
}

public sealed class UpdateViewModel : ObservableObject
{
    private readonly IAppUpdater updater;
    private readonly IUiDispatcher dispatcher;
    private readonly IDelay delay;
    private readonly IAppLog log;
    private readonly ISettingsStore settings;
    private readonly Func<int> activeTranslations;

    private UpdateStage stage;
    private AvailableUpdate? available;
    private int downloadProgress;
    private bool bannerDismissed;
    private bool silentDownload;
    private int operationInProgress;

    public UpdateViewModel(
        IAppUpdater updater,
        IUiDispatcher dispatcher,
        IDelay delay,
        IAppLog log,
        ISettingsStore settings,
        Func<int> activeTranslations)
    {
        this.updater = updater;
        this.dispatcher = dispatcher;
        this.delay = delay;
        this.log = log;
        this.settings = settings;
        this.activeTranslations = activeTranslations;

        if (updater.Support != UpdateSupport.Installed)
        {
            stage = UpdateStage.Unsupported;
        }
        else if (updater.PendingRestart is { } pending)
        {
            available = pending;
            stage = UpdateStage.Downloaded;
        }
        else
        {
            stage = UpdateStage.Idle;
        }
    }

    public UpdateStage Stage => stage;

    public bool ShowsAutoDownload => updater.Support == UpdateSupport.Installed;

    public bool AutoDownload
    {
        get => settings.Current.Update.AutoDownload;
        set
        {
            if (AutoDownload == value)
                return;
            settings.Update(current => current with { Update = current.Update with { AutoDownload = value } });
            OnPropertyChanged();
        }
    }

    public string StatusText => stage switch
    {
        UpdateStage.Checking => "正在检查更新…",
        UpdateStage.UpToDate => "已是最新版本",
        UpdateStage.Available when available is not null => $"发现新版本 {available.Version}",
        UpdateStage.Downloading => string.Create(CultureInfo.InvariantCulture, $"正在下载更新… {downloadProgress}%"),
        UpdateStage.Downloaded when available is not null => $"新版本 {available.Version} 已下载，下次启动时安装",
        UpdateStage.CheckFailed => "检查更新失败，请检查网络后重试",
        UpdateStage.DownloadFailed => "下载更新失败，请重试",
        _ => string.Empty
    };

    public bool CanCheck => updater.Support == UpdateSupport.Installed &&
                            stage is not (UpdateStage.Checking or UpdateStage.Downloading);

    public bool CanDownload => updater.Support == UpdateSupport.Installed &&
                               available is not null &&
                               stage is UpdateStage.Available or UpdateStage.DownloadFailed;

    public bool CanRestart => updater.Support == UpdateSupport.Installed &&
                              stage == UpdateStage.Downloaded;

    public bool IsBannerVisible => !bannerDismissed && (stage == UpdateStage.Downloaded ||
        !silentDownload && stage is UpdateStage.Available or UpdateStage.Downloading or UpdateStage.DownloadFailed);

    public string BannerText => stage switch
    {
        UpdateStage.Available when available is not null => $"发现新版本 {available.Version}",
        UpdateStage.Downloading => string.Create(CultureInfo.InvariantCulture, $"正在下载更新… {downloadProgress}%"),
        UpdateStage.Downloaded when available is not null => $"新版本 {available.Version} 已下载，下次启动时安装",
        UpdateStage.DownloadFailed => "下载更新失败",
        _ => string.Empty
    };

    public string? BannerActionText => stage switch
    {
        UpdateStage.Available => "下载更新",
        UpdateStage.Downloaded => "立即重启",
        UpdateStage.DownloadFailed => "重试",
        _ => null
    };

    public string? RestartConfirmation
    {
        get
        {
            var count = activeTranslations();
            return count > 0
                ? FormattableString.Invariant($"有 {count} 个视频正在翻译。重启会停止翻译，已完成的批次已保存。")
                : null;
        }
    }

    public event EventHandler? RestartRequested;

    public async Task CheckOnStartupAsync(CancellationToken ct)
    {
        if (updater.Support != UpdateSupport.Installed || stage == UpdateStage.Downloaded)
            return;

        try
        {
            await delay.DelayAsync(TimeSpan.FromSeconds(10), ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        await CheckCoreAsync(silent: true, ct).ConfigureAwait(false);
    }

    public Task CheckAsync(CancellationToken ct) => CheckCoreAsync(silent: false, ct);

    private async Task CheckCoreAsync(bool silent, CancellationToken ct)
    {
        if (!ShowsAutoDownload || stage == UpdateStage.Downloaded ||
            Interlocked.CompareExchange(ref operationInProgress, 1, 0) != 0)
            return;
        if (!silent)
            PostUpdate(() => stage = UpdateStage.Checking);

        var sw = Stopwatch.StartNew();
        try
        {
            var found = await updater.CheckAsync(ct).ConfigureAwait(false);
            sw.Stop();
            if (found is not null)
            {
                log.Write("update", FormattableString.Invariant($"update check ok {sw.ElapsedMilliseconds}"));
                if (AutoDownload)
                    await DownloadCoreAsync(found, silent: true, ct).ConfigureAwait(false);
                else
                {
                    PostUpdate(() =>
                    {
                        available = found;
                        silentDownload = false;
                        stage = UpdateStage.Available;
                    });
                }
            }
            else
            {
                log.Write("update", FormattableString.Invariant($"update check none {sw.ElapsedMilliseconds}"));
                PostUpdate(() => stage = silent ? UpdateStage.Idle : UpdateStage.UpToDate);
            }
        }
        catch (OperationCanceledException)
        {
            if (!silent)
                PostUpdate(() => stage = UpdateStage.Idle);
        }
        catch
        {
            sw.Stop();
            log.Write("update", FormattableString.Invariant($"update check failed {sw.ElapsedMilliseconds}"));
            PostUpdate(() => stage = silent ? UpdateStage.Idle : UpdateStage.CheckFailed);
        }
        finally
        {
            Interlocked.Exchange(ref operationInProgress, 0);
        }
    }

    public async Task DownloadAsync(CancellationToken ct)
    {
        if (!CanDownload || available is not { } target ||
            Interlocked.CompareExchange(ref operationInProgress, 1, 0) != 0)
            return;
        try
        {
            await DownloadCoreAsync(target, silent: silentDownload && AutoDownload, ct).ConfigureAwait(false);
        }
        finally
        {
            Interlocked.Exchange(ref operationInProgress, 0);
        }
    }

    private async Task DownloadCoreAsync(AvailableUpdate target, bool silent, CancellationToken ct)
    {
        PostUpdate(() =>
        {
            available = target;
            silentDownload = silent;
            downloadProgress = 0;
            stage = UpdateStage.Downloading;
        });

        var sw = Stopwatch.StartNew();
        try
        {
            await updater.DownloadAsync(
                target,
                pct => PostUpdate(() => downloadProgress = Math.Clamp(pct, 0, 100)),
                ct).ConfigureAwait(false);
            sw.Stop();
            log.Write("update", FormattableString.Invariant($"update download ok {sw.ElapsedMilliseconds}"));
            PostUpdate(() =>
            {
                downloadProgress = 100;
                stage = UpdateStage.Downloaded;
            });
        }
        catch (OperationCanceledException)
        {
            PostUpdate(() => stage = UpdateStage.Available);
        }
        catch
        {
            sw.Stop();
            log.Write("update", FormattableString.Invariant($"update download failed {sw.ElapsedMilliseconds}"));
            PostUpdate(() => stage = UpdateStage.DownloadFailed);
        }
    }

    public void DismissBanner()
    {
        if (bannerDismissed)
            return;
        bannerDismissed = true;
        NotifyAll();
    }

    public void Restart()
    {
        if (!CanRestart)
            return;
        updater.ApplyOnExitAndRestart();
        RestartRequested?.Invoke(this, EventArgs.Empty);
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
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(CanCheck));
        OnPropertyChanged(nameof(CanDownload));
        OnPropertyChanged(nameof(CanRestart));
        OnPropertyChanged(nameof(IsBannerVisible));
        OnPropertyChanged(nameof(BannerText));
        OnPropertyChanged(nameof(BannerActionText));
    }
}
