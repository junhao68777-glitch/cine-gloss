using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using Android.Window;
using CineGloss.App.Android.LocalFiles;
using CineGloss.App.Android.Shell;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Presentation.Navigation;
using CineGloss.Presentation.Settings;
#if CINEGLOSS_SELFTEST
using CineGloss.App.Android.SelfTest;
using CineGloss.App.Android.Pages.Connect;
#endif

namespace CineGloss.App.Android.Home;

[Activity(Name = "com.cinegloss.app.MainActivity", MainLauncher = true, Exported = true,
    LaunchMode = LaunchMode.SingleTask, Theme = "@android:style/Theme.Material.NoActionBar",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout |
        ConfigChanges.SmallestScreenSize | ConfigChanges.Density | ConfigChanges.UiMode |
        ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden)]
public sealed class MainActivity : Activity
{
    private PageHost host = null!;
    private BackCallback back = null!;
    private bool backRegistered;
    private int pendingPickCode;
    private string? pendingPickTarget;
#if CINEGLOSS_SELFTEST
    private readonly CancellationTokenSource lifetime = new();
#endif

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        SetOrientation();
        SystemBars.Configure(Window!);
        back = new BackCallback(() => host.Back());
        if (savedInstanceState is not null)
        {
            pendingPickCode = savedInstanceState.GetInt("pending_pick_code", 0);
            pendingPickTarget = savedInstanceState.GetString("pending_pick_target");
        }
        host = new PageHost(this, MainApplication.Services, IsTablet, StartOpenFilePicker, StartAddFolderPicker, StartRepickFolderPicker);
        host.BackStateChanged += BackStateChanged;
        SetContentView(host);
        UpdateBackCallback();
        OpenMediaSettings(Intent);
        if (savedInstanceState is null)
            HandleTranslationLink(Intent);
        // The view model checks once per process, however often the activity is created.
        _ = MainApplication.Services.Get<ReleaseUpdateViewModel>().CheckOnStartupAsync(CancellationToken.None);
#if CINEGLOSS_SELFTEST
        _ = AppSelfTest.RunAsync(MainApplication.Services);
        _ = RunSelfTestCommandAsync(Intent);
#endif
    }

    protected override void OnSaveInstanceState(Bundle outState)
    {
        base.OnSaveInstanceState(outState);
        if (pendingPickCode != 0)
        {
            outState.PutInt("pending_pick_code", pendingPickCode);
            if (pendingPickTarget is not null)
                outState.PutString("pending_pick_target", pendingPickTarget);
        }
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
#pragma warning disable CS0618
        base.OnActivityResult(requestCode, resultCode, data);
#pragma warning restore CS0618
        var target = pendingPickTarget;
        if (requestCode == pendingPickCode)
        {
            pendingPickCode = 0;
            pendingPickTarget = null;
        }
        if (resultCode != Result.Ok || data?.Data is not { } uri)
            return;

        if (requestCode == DocumentPicks.OpenVideo)
        {
            _ = MainApplication.Services.Get<LocalMediaActions>().OpenFileAsync(
                this,
                uri,
                MainApplication.Services,
                host.ShowToast,
                () => host.Navigate(new PageRequest(PageKey.Settings) { OpenLibrarySettings = true }));
        }
        else if (requestCode == DocumentPicks.AddFolder)
        {
            _ = MainApplication.Services.Get<LocalMediaActions>().AddFolderAsync(this, uri, host.ShowToast);
        }
        else if (requestCode == DocumentPicks.RepickFolder &&
            long.TryParse(target, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var grantId))
        {
            _ = MainApplication.Services.Get<LocalMediaActions>().RepickFolderAsync(this, grantId, uri, host.ShowToast);
        }
        else if (requestCode == DocumentPicks.RepickFile && !string.IsNullOrEmpty(target))
        {
            _ = MainApplication.Services.Get<LocalMediaActions>().RepickFileAsync(
                this,
                target,
                uri,
                MainApplication.Services,
                host.ShowToast,
                () => host.Navigate(new PageRequest(PageKey.Settings) { OpenLibrarySettings = true }));
        }
    }

    internal void StartRepickFilePicker(string path)
    {
        pendingPickCode = DocumentPicks.RepickFile;
        pendingPickTarget = path;
        if (!DocumentPicks.PickVideo(this, DocumentPicks.RepickFile))
        {
            pendingPickCode = 0;
            pendingPickTarget = null;
            host.ShowToast("打不开系统的文件选择界面");
        }
    }

    internal void StartOpenFilePicker()
    {
        pendingPickCode = DocumentPicks.OpenVideo;
        pendingPickTarget = null;
        if (!DocumentPicks.PickVideo(this))
        {
            pendingPickCode = 0;
            host.ShowToast("打不开系统的文件选择界面");
        }
    }

    internal void StartAddFolderPicker()
    {
        pendingPickCode = DocumentPicks.AddFolder;
        pendingPickTarget = null;
        if (!DocumentPicks.PickFolder(this))
        {
            pendingPickCode = 0;
            host.ShowToast("打不开系统的文件选择界面");
        }
    }

    internal void StartRepickFolderPicker(long grantId)
    {
        pendingPickCode = DocumentPicks.RepickFolder;
        pendingPickTarget = grantId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (!DocumentPicks.PickFolder(this, DocumentPicks.RepickFolder))
        {
            pendingPickCode = 0;
            pendingPickTarget = null;
            host.ShowToast("打不开系统的文件选择界面");
        }
    }

    protected override void OnStart()
    {
        base.OnStart();
        host.OnForeground();
        _ = Task.Run(() =>
        {
            MainApplication.Services.Get<Playback.Probe.ProbeSchedule>().Start();
            MainApplication.Services.Get<Infrastructure.Library.MetadataService>().Start();
        });
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        OpenMediaSettings(intent);
        HandleTranslationLink(intent);
#if CINEGLOSS_SELFTEST
        _ = RunSelfTestCommandAsync(intent);
#endif
    }

    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        SetOrientation();
        host.SetTabletLayout(IsTablet);
        host.RequestApplyInsets();
    }

    protected override void OnDestroy()
    {
#if CINEGLOSS_SELFTEST
        lifetime.Cancel();
        lifetime.Dispose();
#endif
        host.BackStateChanged -= BackStateChanged;
        if (backRegistered)
            OnBackInvokedDispatcher!.UnregisterOnBackInvokedCallback(back);
        host.Release();
        back.Dispose();
        base.OnDestroy();
    }

    private void OpenMediaSettings(Intent? intent)
    {
        if (intent?.GetBooleanExtra("open_media_settings", false) == true)
            host.Navigate(new PageRequest(PageKey.Settings) { OpenLibrarySettings = true });
    }

    private void HandleTranslationLink(Intent? intent)
    {
        if (!Translation.TranslationLink.TryRead(intent, out var mediaId, out var trackId))
            return;
        Translation.TranslationLink.MarkHandled(intent);
        _ = MainApplication.Services.OpenTranslationAsync(
            this,
            mediaId,
            trackId,
            host.ShowToast,
            () => host.Navigate(new PageRequest(PageKey.Settings) { OpenLibrarySettings = true }));
    }

    private bool IsTablet => (Resources?.Configuration?.SmallestScreenWidthDp ?? 0) >= Ui.Theme.Dimens.TabletBreakpoint;

    private void SetOrientation() => RequestedOrientation = IsTablet ? ScreenOrientation.Unspecified : ScreenOrientation.Portrait;

    private void BackStateChanged(object? sender, EventArgs args) => UpdateBackCallback();

    private void UpdateBackCallback()
    {
        if (backRegistered == host.CanHandleBack)
            return;
        backRegistered = host.CanHandleBack;
        if (backRegistered)
            OnBackInvokedDispatcher!.RegisterOnBackInvokedCallback(0, back);
        else
            OnBackInvokedDispatcher!.UnregisterOnBackInvokedCallback(back);
    }

    private sealed class BackCallback(Action action) : Java.Lang.Object, IOnBackInvokedCallback
    {
        public void OnBackInvoked() => action();
    }

#if CINEGLOSS_SELFTEST
    private async Task RunSelfTestCommandAsync(Intent? intent)
    {
        var token = lifetime.Token;
        if (intent?.GetStringExtra("cg_connect") is { } address)
            await AppSelfTest.ConnectAsync(MainApplication.Services, address, intent.GetStringExtra("cg_user") ?? string.Empty, token);
        if (token.IsCancellationRequested)
            return;
        if (intent?.GetStringExtra("cg_seed") is "watch" or "clear")
            WatchHistorySeed.Apply(MainApplication.Services, intent.GetStringExtra("cg_seed") == "clear");
        if (intent?.GetStringExtra("cg_offline") == "1")
        {
            var states = MainApplication.Services.Get<MediaServerStates>();
            foreach (var status in states.All)
                states.Set(status with { State = ServerState.Offline });
        }
        if (intent?.GetStringExtra("cg_server") is { Length: > 0 } serverAction)
        {
            var repo = MainApplication.Services.Get<IMediaServerRepository>();
            var states = MainApplication.Services.Get<MediaServerStates>();
            foreach (var status in states.All)
            {
                if (repo.Find(status.Id) is not { } info ||
                    !Uri.TryCreate(info.Address, UriKind.Absolute, out var uri) ||
                    !string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (string.Equals(serverAction, "expire", StringComparison.OrdinalIgnoreCase))
                    states.Set(status with { State = ServerState.Expired });
                else if (string.Equals(serverAction, "restore", StringComparison.OrdinalIgnoreCase))
                    states.Set(status with { State = ServerState.Online });
            }
        }
        if (intent?.GetStringExtra("cg_crash") is { } crash)
        {
            if (crash == "native")
                SelfTestDiagnostics.CrashNative();
            if (crash == "managed")
                host.Post(() => throw new InvalidOperationException("Self-test managed crash"));
        }
        if (intent?.GetStringExtra("cg_check") == "privacy")
            await Task.Run(() => SelfTestDiagnostics.CheckPrivacy(MainApplication.Services), token);
        if (intent?.GetStringExtra("cg_ai") is { Length: > 0 } aiAction)
            TranslationSelfTest.ApplyAiCommand(MainApplication.Services, aiAction,
                intent.GetStringExtra("cg_ai_url"), intent.GetStringExtra("cg_ai_batch"));
        if (string.Equals(intent?.GetStringExtra("cg_notify"), "reset", StringComparison.OrdinalIgnoreCase))
        {
            Translation.NotificationPermission.Reset(this);
            MainApplication.Services.Get<IAppLog>().Write("notify.selftest", "action=reset");
        }
        if (intent?.GetStringExtra("cg_translate") is { Length: > 0 } translateAction)
            _ = TranslationSelfTest.RunTranslateCommandAsync(MainApplication.Services, translateAction, token);
        if (string.Equals(intent?.GetStringExtra("cg_dict"), "slow", StringComparison.OrdinalIgnoreCase))
            MainApplication.Services.Get<Lexicon.AndroidLexicon>().RestartSlow();
        if (intent?.GetStringExtra("cg_local") is { Length: > 0 } localAction)
            ApplyLocalSelfTest(localAction);
        if (intent?.GetStringExtra("cg_probe") is { Length: > 0 } probeAction)
            _ = ProbeSelfTest.RunAsync(this, MainApplication.Services, probeAction, token);
        if (intent?.GetStringExtra("cg_tmdb") is { Length: > 0 } tmdbAction)
            TmdbSelfTest.ApplyCommand(MainApplication.Services, tmdbAction);
        if (intent?.GetStringExtra("cg_update") is { Length: > 0 } updateAction)
            _ = UpdateSelfTest.ApplyCommandAsync(MainApplication.Services, updateAction, token);

        if (intent?.GetStringExtra("cg_play") is { Length: > 0 } mediaTitle)
        {
            var audioIndex = intent.GetIntExtra("cg_audio", -1);
            if (audioIndex < 0 && int.TryParse(intent.GetStringExtra("cg_audio"), out var picked))
                audioIndex = picked;
            await MainApplication.Services.OpenSelfTestPlaybackAsync(this, mediaTitle,
                intent.GetStringExtra("cg_episode"), audioIndex >= 0 ? audioIndex : null,
                bypassSubtitleCache: string.Equals(intent.GetStringExtra("cg_subcache"), "off", StringComparison.OrdinalIgnoreCase),
                playerScript: intent.GetStringExtra("cg_player"));
            return;
        }

        switch (intent?.GetStringExtra("cg_page"))
        {
            case "gallery":
                var gallery = new StyleGalleryPage(this);
                var top = host.RootWindowInsets?.GetInsets(global::Android.Views.WindowInsets.Type.SystemBars() |
                    global::Android.Views.WindowInsets.Type.DisplayCutout()).Top ?? 0;
                gallery.SetPadding(0, top, 0, 0);
                host.ReplacePage(gallery);
                break;
            case "connect": host.OpenConnection(new ServerConnectRequest()); break;
            case "movies": host.Navigate(new PageRequest(PageKey.Movies)); break;
            case "tv": host.Navigate(new PageRequest(PageKey.Tv)); break;
            case "recent": host.Navigate(new PageRequest(PageKey.Recent)); break;
            case "settings": host.Navigate(new PageRequest(PageKey.Settings)); break;
            case "settings-media": host.Navigate(new PageRequest(PageKey.Settings) { OpenLibrarySettings = true }); break;
            case "settings-ai":
                host.Navigate(new PageRequest(PageKey.Settings));
                host.ReplacePage(new Pages.Settings.SettingsPage(this, MainApplication.Services, IsTablet, host.OpenConnection, "ai"));
                break;
            case "settings-about":
                host.Navigate(new PageRequest(PageKey.Settings));
                host.ReplacePage(new Pages.Settings.SettingsPage(this, MainApplication.Services, IsTablet, host.OpenConnection, "about"));
                break;
            case "settings-cache":
                host.Navigate(new PageRequest(PageKey.Settings));
                host.ReplacePage(new Pages.Settings.SettingsPage(this, MainApplication.Services, IsTablet, host.OpenConnection,
                    "cache", showToast: host.ShowToast));
                break;
            case "detail-parity":
                if (WatchHistorySeed.Show(MainApplication.Services.Get<ILibraryRepository>()) is { } show)
                    host.Navigate(new PageRequest(PageKey.Detail, show.Id));
                break;
            case "detail-first":
                var first = MainApplication.Services.Get<ILibraryRepository>().ListTitles(MediaKind.Tv).FirstOrDefault();
                if (first is not null)
                    host.Navigate(new PageRequest(PageKey.Detail, first.Id));
                break;
            case "home": host.Navigate(new PageRequest(PageKey.Home)); break;
            case "first":
                host.ReplacePage(new Pages.Home.FirstUsePage(this,
                    () => host.OpenConnection(new ServerConnectRequest()),
                    StartAddFolderPicker,
                    StartOpenFilePicker));
                break;
        }
    }

    private void ApplyLocalSelfTest(string action)
    {
        var log = MainApplication.Services.Get<IAppLog>();
        if (string.Equals(action, "age", StringComparison.OrdinalIgnoreCase))
        {
            MainApplication.Services.Get<SyncCoordinator>().AgeLastCompleted(TimeSpan.FromMinutes(11));
            log.Write("local.selftest", "action=age");
            return;
        }

        if (string.Equals(action, "release", StringComparison.OrdinalIgnoreCase))
        {
            var grants = MainApplication.Services.Get<ILocalGrantStore>();
            foreach (var grant in grants.List())
            {
                if (string.Equals(grant.DisplayName, "CgA4", StringComparison.OrdinalIgnoreCase) ||
                    grant.DocumentKey?.Contains("CgA4", StringComparison.OrdinalIgnoreCase) == true)
                {
                    DocumentPicks.TryReleasePersistablePermission(this, grant.SystemUri);
                    log.Write("local.selftest", $"action=release grant={grant.Id}");
                }
            }
            _ = MainApplication.Services.Get<LocalGrantStates>().RefreshAsync();
        }
    }
#endif
}
