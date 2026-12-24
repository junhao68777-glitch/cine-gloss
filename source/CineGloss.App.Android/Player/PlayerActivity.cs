using System.ComponentModel;
using System.Globalization;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Configuration = Android.Content.Res.Configuration;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Text;
using Android.Views;
using Android.Widget;
using Android.Window;
using CineGloss.App.Android.Home;
using CineGloss.App.Android.Lexicon;
using CineGloss.App.Android.LocalFiles;
using CineGloss.App.Android.Playback;
using CineGloss.App.Android.Player.Translate;
using CineGloss.App.Android.Player.Translate.Trace;
using CineGloss.App.Android.Shell;
using CineGloss.App.Android.Translation;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Input;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;
using CineGloss.Core.Translation.Tracing;
using CineGloss.Infrastructure.MediaServers;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Player.Lookup;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Player.Translation;
using CineGloss.Presentation.Text;
using CineGloss.Presentation.Threading;
using ITimer = CineGloss.Presentation.Threading.ITimer;
using Menu = CineGloss.App.Android.Ui.Controls.PopupMenu;

namespace CineGloss.App.Android.Player;

[Activity(Name = "com.cinegloss.app.PlayerActivity", Exported = false, LaunchMode = LaunchMode.SingleTask,
    Theme = "@android:style/Theme.Material.NoActionBar", ScreenOrientation = ScreenOrientation.Behind,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout |
        ConfigChanges.SmallestScreenSize | ConfigChanges.Density | ConfigChanges.UiMode |
        ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.Navigation)]
public sealed class PlayerActivity : Activity, IObserver<PlaybackState>
{
    private PlayerHost host = null!;
    private PlayerViewModel? model;
    private Media3PlaybackEngine engine = null!;
    private FrameLayout root = null!;
    private LinearLayout content = null!;
    private VideoSurfaceLayout video = null!;
    private LinearLayout top = null!;
    private View topShade = null!;
    private View bottomShade = null!;
    private LandscapeControls landscapeControls = null!;
    private PortraitControls portraitControls = null!;
    private Ui.Controls.Spinner buffering = null!;
    private OrientationController orientation = null!;
    private BackCallback back = null!;
    private static readonly TimeSpan BufferingSpinnerDelay = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan SeekSpinnerDelay = TimeSpan.FromMilliseconds(600);
    private ITimer hideTimer = null!;
    private ITimer bufferingTimer = null!;
    private ITimer seekSpinnerTimer = null!;
    private IDisposable? playbackSubscription;
    private PopupWindow? menu;
    private bool controlsVisible = true;
    private bool isBuffering;
    private long seekGraceUntilTick;
    private bool landscape;
    private bool closing;
    private bool startPlayback;
    private PausePolicy pausePolicy = null!;
    private Banner notice = null!;
    private View? connectionPrompt;
    private string serverName = "媒体服务器";
    private GestureLayer gestures = null!;
    private LevelIndicator brightness = null!;
    private LevelIndicator volume = null!;
    private TextView seekPreview = null!;
    private TextView playerToast = null!;
    private OpeningView openingView = null!;
    private SubtitleOverlay subtitleOverlay = null!;
    private CueStripView persistentCueStrip = null!;
    private SubtitleStatusView landscapeStatus = null!;
    private SubtitleStatusView portraitStatus = null!;
    private SubtitleList portraitList = null!;
    private SubtitlePanel subtitlePanel = null!;
    private TranslatePanelView? translatePanelView;
    private TranslateSheet? translateSheet;
    private SubtitleExport? subtitleExport;
    private RequestTraceView? traceView;
    private bool pausedByTrace;
    private bool translatePageOpen;
    private bool pendingTranslateOpen;
    private string? pendingTrackId;
    private WordTapResolver wordTapResolver = null!;
    private LookupCardHost lookupCardHost = null!;
    private ISettingsStore settingsStore = null!;
    private SubtitleSettings subtitleSettings = new();
    private PlaybackSettings playbackSettings = new();
    private bool opening;
    private bool errorShown;
    private bool isServerMedia;
    private bool isSingleLocalFile;
    private bool fromOpenWith;
    private bool isTablet;

    /// <summary>Space the landscape control card takes above the picture's bottom edge, with a gap, in dp.</summary>
    private const float ControlsClearance = 150;
    private bool startedOnce;
    private ReconnectPhase lastConnectionPhase = ReconnectPhase.Connected;
#if CINEGLOSS_SELFTEST
    internal static PlayerActivity? CurrentInstance { get; private set; }
#endif

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        var services = MainApplication.Services;
        host = services.Get<PlayerHost>();
        if (host.Current is not { } current || host.Engine is not { } playback || host.Session is not { } session)
        {
            Finish();
            return;
        }

        if (TranslationLink.TryRead(Intent, out var linkMediaId, out var linkTrackId))
        {
            TranslationLink.MarkHandled(Intent);
            if (!string.Equals(session.MediaId, linkMediaId, StringComparison.Ordinal))
            {
                engine = playback;
                _ = SwitchToTranslationAsync(linkMediaId, linkTrackId);
                return;
            }
            pendingTranslateOpen = true;
            pendingTrackId = linkTrackId;
        }
        else if (session.OpenTranslationPanel)
        {
            pendingTranslateOpen = true;
        }

        model = current;
        engine = playback;
        fromOpenWith = Intent?.GetBooleanExtra("from_open_with", false) == true;
#if CINEGLOSS_SELFTEST
        CurrentInstance = this;
#endif
        startPlayback = savedInstanceState is null && !session.OpenTranslationPanel && !pendingTranslateOpen;
        var log = services.Get<IAppLog>();
        log.Write("player.activity_created", string.Empty);
        pausePolicy = new PausePolicy(this, engine, log);
        if (session.Source is ServerVideoSource remote)
        {
            isServerMedia = true;
            serverName = services.Get<IMediaServerRepository>().Find(remote.Media.ServerRowId)?.Name ?? serverName;
        }
        else if (LocalFilePath.TryParse(session.Source.Identity.Path, out var grantId, out _))
        {
            isSingleLocalFile = services.Get<ILocalGrantStore>().Find(grantId)?.Kind == LocalGrantKind.File;
        }
        var smallestWidth = Resources?.Configuration?.SmallestScreenWidthDp ?? 0;
        isTablet = smallestWidth >= Dimens.TabletBreakpoint;
        settingsStore = services.Get<ISettingsStore>();
        subtitleSettings = settingsStore.Current.Subtitle;
        playbackSettings = settingsStore.Current.Playback;
        var timers = services.Get<ITimerFactory>();
        hideTimer = timers.Create(TimeSpan.FromSeconds(3.5), repeating: false);
        hideTimer.Tick += (_, _) => SetControlsVisible(false);
        bufferingTimer = timers.Create(BufferingSpinnerDelay, repeating: false);
        bufferingTimer.Tick += (_, _) => ShowBufferingSpinnerIfActive();
        seekSpinnerTimer = timers.Create(SeekSpinnerDelay, repeating: false);
        seekSpinnerTimer.Tick += (_, _) => ShowBufferingSpinnerIfActive();
        orientation = new OrientationController(this, isTablet);

        var item = services.Get<IMediaItemRepository>().Find(session.MediaId);
        var title = item?.Binding?.Title ?? model.Title;
        var episode = item?.Identification is { Season: { } season, Episode: { } number }
            ? $"第 {season} 季 · 第 {number} 集" : null;
        if (episode is not null && item?.Binding is { } binding &&
            services.Get<ILibraryRepository>().GetTitle(binding.TitleId)?.Files
                .FirstOrDefault(file => file.MediaId == session.MediaId)?.EpisodeName is { Length: > 0 } episodeName)
            episode = $"{episode} · {episodeName}";

        SystemBars.Configure(Window!);
        root = new FrameLayout(this);
        root.SetBackgroundColor(Palette.Black);
        root.SetOnApplyWindowInsetsListener(new InsetsListener(this));
        content = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.AddView(content, new FrameLayout.LayoutParams(-1, -1));
        video = new VideoSurfaceLayout(this, engine);
        content.AddView(video);
        subtitleOverlay = new SubtitleOverlay(this, isTablet);
        video.AddView(subtitleOverlay, new FrameLayout.LayoutParams(-1, -2, GravityFlags.Bottom | GravityFlags.CenterHorizontal));
        wordTapResolver = new WordTapResolver(VisibleWordViews, Dp(12));
        gestures = new GestureLayer(this, model, timers, ToggleControls, () => TogglePlay(showControls: false), ShowSeekPreview, ShowLevel,
            OnDoubleTapSide, () => playbackSettings.SwipeAdjustsLevels, TryJump,
            (wx, wy) => opening ? null : wordTapResolver.WordAt(wx, wy),
            (word, time) => OpenWord(word, time),
            (wx, wy) => opening ? null : subtitleOverlay.TranslationCueAt(wx, wy),
            cueIndex => model?.ToggleTranslation(cueIndex));
        video.AddView(gestures, new FrameLayout.LayoutParams(-1, -1));
        persistentCueStrip = new CueStripView(this, model, TryJump, ShowControls) { Visibility = ViewStates.Gone };
        video.AddView(persistentCueStrip, new FrameLayout.LayoutParams(-1, Dp(24), GravityFlags.Bottom)
        {
            LeftMargin = Dp(34), RightMargin = Dp(34), BottomMargin = Dp(12)
        });
        topShade = Shade(top: true);
        video.AddView(topShade, new FrameLayout.LayoutParams(-1, Dp(96), GravityFlags.Top));
        bottomShade = Shade(top: false);
        video.AddView(bottomShade, new FrameLayout.LayoutParams(-1, Dp(170), GravityFlags.Bottom));
        buffering = new Ui.Controls.Spinner(this) { Visibility = ViewStates.Gone };
        video.AddView(buffering, new FrameLayout.LayoutParams(Dp(Dimens.SpinnerSize), Dp(Dimens.SpinnerSize), GravityFlags.Center));
        openingView = new OpeningView(this, timers);
        video.AddView(openingView, new FrameLayout.LayoutParams(-1, -1));

        top = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        top.SetGravity(GravityFlags.CenterVertical);
        top.SetPadding(Dp(8), Dp(6), Dp(8), Dp(6));
        var returnButton = new PlaybackIconButton(this, 48, 22);
        returnButton.SetIcon(Resource.Drawable.ic_back, "返回");
        returnButton.Click += (_, _) => GoBack();
        top.AddView(returnButton);
        var titleStack = new LinearLayout(this) { Orientation = Orientation.Vertical };
        var titleText = ControlHelpers.Text(this, title, TextRole.TopNavLabel);
        titleText.SetSingleLine();
        titleText.Ellipsize = TextUtils.TruncateAt.End;
        titleStack.AddView(titleText);
        if (episode is not null)
            titleStack.AddView(ControlHelpers.Text(this, episode, TextRole.Caption));
        top.AddView(titleStack, new LinearLayout.LayoutParams(0, -2, 1) { LeftMargin = Dp(8), RightMargin = Dp(8) });
        video.AddView(top, new FrameLayout.LayoutParams(-1, -2, GravityFlags.Top));

        seekPreview = GestureText(TextRole.BodyStrong, 18);
        video.AddView(seekPreview, new FrameLayout.LayoutParams(-2, -2, GravityFlags.Center));
        brightness = new LevelIndicator(this, timers, Resource.Drawable.ic_sun);
        volume = new LevelIndicator(this, timers, Resource.Drawable.ic_vol);
        video.AddView(brightness, new FrameLayout.LayoutParams(-2, -2, GravityFlags.Center));
        video.AddView(volume, new FrameLayout.LayoutParams(-2, -2, GravityFlags.Center));

        landscapeControls = new LandscapeControls(this, this, model, orientation.HasFullScreenButton);
        video.AddView(landscapeControls, new FrameLayout.LayoutParams(-1, -2, GravityFlags.Bottom)
        {
            LeftMargin = Dp(20), RightMargin = Dp(20), BottomMargin = Dp(12)
        });
        landscapeStatus = new SubtitleStatusView(this, pill: true, RetrySubtitles, isSingleLocalFile ? RequestAddSubtitle : null);
        video.AddView(landscapeStatus, new FrameLayout.LayoutParams(-2, -2, GravityFlags.Bottom | GravityFlags.CenterHorizontal)
        {
            BottomMargin = Dp(ControlsClearance)
        });
        portraitControls = new PortraitControls(this, this, model, title, episode, orientation.HasFullScreenButton);
        portraitStatus = new SubtitleStatusView(this, pill: false, RetrySubtitles, isSingleLocalFile ? RequestAddSubtitle : null);
        portraitList = new SubtitleList(this, model, TryJump, () => model?.Lookup, (word, time) => OpenWord(word, time),
            onTranslationTap: cueIndex => model?.ToggleTranslation(cueIndex)) { Visibility = ViewStates.Gone };
        portraitControls.SubtitleArea.AddView(portraitList, new FrameLayout.LayoutParams(-1, -1));
        portraitControls.SubtitleArea.AddView(portraitStatus, new FrameLayout.LayoutParams(-1, -1));
        content.AddView(portraitControls, new LinearLayout.LayoutParams(-1, 0, 1));
        playerToast = GestureText(TextRole.ButtonSmall, Dimens.PillRadius);
        root.AddView(playerToast, new FrameLayout.LayoutParams(-2, -2, GravityFlags.Top | GravityFlags.CenterHorizontal)
        {
            TopMargin = Dp(18)
        });

        notice = new Banner(this) { Visibility = ViewStates.Gone };
        notice.Action.Click += (_, _) => _ = GoToLibrarySettingsAsync();
        subtitlePanel = new SubtitlePanel(
            this, model, isTablet, TryJump, RetrySubtitles,
            () =>
            {
                translatePageOpen = false;
                if (model is { IsSidePanelOpen: true })
                    ToggleSidePanel();
            },
            tab => translatePageOpen = tab == SubtitlePanel.PanelTab.Translation,
            isSingleLocalFile ? RequestAddSubtitle : null);
        var panelMargin = Dp(10);
        root.AddView(subtitlePanel, new FrameLayout.LayoutParams(subtitlePanel.PanelWidthPx, -1, GravityFlags.Right)
        {
            TopMargin = panelMargin, BottomMargin = panelMargin, RightMargin = panelMargin
        });
        if (host.Translation is { } translation && model.Subtitles is { } playerSubtitles)
        {
            translatePanelView = new TranslatePanelView(this, translation, playerSubtitles, isTablet)
            {
                DialogHost = () => root,
                PlayheadProvider = () => engine.CurrentState.Duration is { TotalSeconds: > 0 } dur
                    ? engine.CurrentState.Position.TotalSeconds / dur.TotalSeconds
                    : null,
                ToastRequested = msg => model?.ShowToastMessage(msg),
                TranslationIndicatorChanged = UpdateTranslateButtons
            };
            translateSheet = new TranslateSheet(this, translatePanelView, () =>
            {
                translatePageOpen = false;
                translateSheet?.Hide();
                ShowControls();
            });
            root.AddView(translateSheet, new FrameLayout.LayoutParams(-1, -1));
            traceView = new RequestTraceView(this, services.Get<IRequestTraceStore>(), isTablet)
            {
                Elevation = Dp(28)
            };
            traceView.Closed += () =>
            {
                if (pausedByTrace)
                {
                    model?.ResumeAfterOverlay(pausedByTrace);
                    pausedByTrace = false;
                }
            };
            traceView.ToastRequested += msg => model?.ShowToastMessage(msg);
            translatePanelView.TraceRequested += target =>
            {
                if (traceView is null || model is null)
                    return;
                pausedByTrace = model.PauseForOverlay();
                _ = traceView.OpenAsync(target);
            };
            subtitleExport = new SubtitleExport(this, log, msg => model?.ShowToastMessage(msg));
            translatePanelView.ExportRequested += file => subtitleExport.Begin(file);
            translatePanelView.PermissionRequested += () => NotificationPermission.RequestOnce(this);
            root.AddView(traceView, new FrameLayout.LayoutParams(-1, -1));
            playerToast.Elevation = Dp(36);
            playerToast.BringToFront();
        }
        lookupCardHost = new LookupCardHost(
            this,
            span => wordTapResolver.BoxOf(span),
            GetSubtitleTopInWindow,
            () => landscape && model?.IsSidePanelOpen == true ? Dp(isTablet ? 400 : 360) : 0,
            (wx, wy) => opening ? null : wordTapResolver.WordAt(wx, wy),
            (word, time) => OpenWord(word, time),
            () => model?.Lookup?.CloseCard(),
            sheetHeight => portraitList.EnsureCurrentVisibleAbove(sheetHeight),
            log);
        root.AddView(lookupCardHost, new FrameLayout.LayoutParams(-1, -1));
        root.AddView(notice, new FrameLayout.LayoutParams(-1, -2, GravityFlags.Top)
        {
            LeftMargin = Dp(16), RightMargin = Dp(16), TopMargin = Dp(8)
        });

        back = new BackCallback(GoBack);
        OnBackInvokedDispatcher!.RegisterOnBackInvokedCallback(0, back);
        engine.VideoSizeChanged += video.SetVideoSize;
        engine.Failed += ShowError;
        engine.LoopSeeking += NoteUserSeek;
        model.PropertyChanged += ModelChanged;
        if (model.Subtitles is { } subs)
            subs.PropertyChanged += SubtitlesChanged;
        if (model.Lookup is { } lookup)
        {
            lookup.PropertyChanged += LookupChanged;
            lookup.MarksChanged += LookupMarksChanged;
        }
        playbackSubscription = engine.State.Subscribe(this);

        SetContentView(root);
        ApplyOrientation(Resources!.Configuration!.Orientation);
        root.Post(orientation.FollowDevice);
        if (engine.ErrorMessage is { } failure)
        {
            ApplyOpening(false);
            ShowError(failure);
        }
        else if (!host.Opening.IsCompletedSuccessfully)
        {
            ApplyOpening(true);
            _ = ObserveOpeningAsync(host.Opening);
        }
        else
        {
            ApplyOpening(false);
            FlushPendingTranslation();
        }
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        Intent = intent;
        if (intent?.GetBooleanExtra("switch_open_with", false) == true && intent.Data is { } openWithUri)
        {
            _ = SwitchToOpenWithAsync(openWithUri);
            return;
        }
        if (!TranslationLink.TryRead(intent, out var linkMediaId, out var linkTrackId))
            return;
        TranslationLink.MarkHandled(intent);
        if (host.Session is { } currentSession &&
            string.Equals(currentSession.MediaId, linkMediaId, StringComparison.Ordinal))
        {
            pendingTranslateOpen = true;
            pendingTrackId = linkTrackId;
            FlushPendingTranslation();
        }
        else
        {
            _ = SwitchToTranslationAsync(linkMediaId, linkTrackId);
        }
    }

    private async Task SwitchToOpenWithAsync(global::Android.Net.Uri uri)
    {
        await CloseAsync(moveToBack: false);
        using var reopen = new Intent(this, typeof(OpenWithActivity));
        reopen.SetAction(global::Android.Content.Intent.ActionView);
        reopen.SetData(uri);
        reopen.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.NewTask);
        StartActivity(reopen);
    }

    private async Task SwitchToTranslationAsync(string mediaId, string? trackId)
    {
        await CloseAsync(moveToBack: false);
        using var intent = TranslationLink.For(this, typeof(MainActivity), mediaId, trackId);
        StartActivity(intent);
    }

    private void FlushPendingTranslation()
    {
        if (closing || IsDestroyed || model is null || opening)
            return;
        if (pendingTranslateOpen)
        {
            pendingTranslateOpen = false;
            ShowTranslatePage();
        }
        TrySelectPendingTrack();
    }

    private void TrySelectPendingTrack()
    {
        if (string.IsNullOrEmpty(pendingTrackId) || model?.Subtitles is not { Status: SubtitleLoadStatus.Ready } subs)
            return;
        var match = subs.TrackItems.FirstOrDefault(t => t.Id == pendingTrackId && t.IsEnabled && !t.IsDisplayOnly);
        if (match is not null)
        {
            var id = pendingTrackId;
            pendingTrackId = null;
            if (!match.IsSelected)
                subs.SelectTrack(id);
        }
        else
        {
            pendingTrackId = null;
        }
    }

    private void ApplyOpening(bool value)
    {
        opening = value;
        gestures.Enabled = !value;
        landscapeControls.SetOpening(value);
        portraitControls.SetOpening(value);
        if (value)
        {
            UpdateBufferingSpinner(false);
            openingView.Show();
            hideTimer.Stop();
            landscapeControls.Animate()?.Cancel();
            landscapeControls.Visibility = ViewStates.Gone;
            bottomShade.Animate()?.Cancel();
            bottomShade.Visibility = ViewStates.Gone;
            SetControlsVisible(true);
        }
        else
        {
            openingView.Hide();
            RestoreSidePanel();
        }
        UpdateSubtitleOverlay(animate: false);
        UpdatePortraitList();
        UpdateSubtitleStatus();
    }

    private async Task ObserveOpeningAsync(Task openTask)
    {
        try
        {
            await openTask;
            if (closing || IsDestroyed || model is null)
                return;
            ApplyOpening(false);
            Render();
            ShowControls();
            FlushPendingTranslation();
        }
        catch (PlaybackOpenException error)
        {
            if (closing || IsDestroyed)
                return;
            openingView.Hide();
            ShowError(error.Message);
        }
        catch (System.OperationCanceledException) { }
    }

    protected override void OnStart()
    {
        base.OnStart();
        if (model is not null)
        {
            host.WatchingMediaId = host.Session?.MediaId;
            subtitleSettings = settingsStore.Current.Subtitle;
            playbackSettings = settingsStore.Current.Playback;
            if (startedOnce)
                host.SubtitleRetry?.RetryNow();
            startedOnce = true;
            orientation.Start();
            pausePolicy.Start();
            Render();
            translatePanelView?.Refresh();
            UpdateSubtitleOverlay(animate: false);
            UpdatePortraitList();
            ShowControls();
        }
    }

    protected override void OnResume()
    {
        base.OnResume();
        if (model is not null && startPlayback)
        {
            startPlayback = false;
            if (pausePolicy.RequestPlayback())
                engine.SetPaused(false);
        }
    }

    protected override void OnStop()
    {
        host.WatchingMediaId = null;
        if (model is not null)
        {
            model.Lookup?.NotifyManualPlayToggle();
            hideTimer.Stop();
            orientation.Stop();
            UpdateBufferingSpinner(false);
            gestures.Cancel();
            brightness.Hide();
            volume.Hide();
            pausePolicy.Stop();
        }
        base.OnStop();
    }

    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        if (model is not null)
            ApplyOrientation(newConfig.Orientation);
    }

    private void ApplyOrientation(global::Android.Content.Res.Orientation value)
    {
        menu?.Dismiss();
        model?.Lookup?.CloseCard();
        landscape = value == global::Android.Content.Res.Orientation.Landscape;
        traceView?.SetLandscape(landscape);
        if (model is not null)
            model.LookupIncludesReferenceCue = !landscape;
        var keepTranslate = translatePageOpen ||
            (landscape ? translateSheet is { IsOpen: true } : model is { IsSidePanelOpen: true } && subtitlePanel.IsTranslateTab);
        if (!landscape)
        {
            if (model is { IsSidePanelOpen: true })
                model.ToggleSidePanel();
            if (keepTranslate && translatePanelView is not null && translateSheet is not null)
            {
                translateSheet.SetContent(translatePanelView);
                translateSheet.Show(animate: false);
                translatePageOpen = true;
            }
        }
        else
        {
            translateSheet?.Hide();
            if (keepTranslate && translatePanelView is not null)
            {
                subtitlePanel.AttachTranslateView(translatePanelView);
                subtitlePanel.SelectTab(SubtitlePanel.PanelTab.Translation);
                translatePageOpen = true;
            }
        }
        video.Landscape = landscape;
        video.LayoutParameters = new LinearLayout.LayoutParams(-1, landscape ? 0 : -2, landscape ? 1 : 0);
        portraitControls.Visibility = landscape ? ViewStates.Gone : ViewStates.Visible;
        if (!landscape)
        {
            landscapeControls.Animate()?.Cancel();
            landscapeControls.Alpha = 0;
            landscapeControls.Visibility = ViewStates.Gone;
            bottomShade.Animate()?.Cancel();
            bottomShade.Alpha = 0;
            bottomShade.Visibility = ViewStates.Gone;
        }
        if (Window?.InsetsController is { } bars)
        {
            bars.SystemBarsBehavior = (int)WindowInsetsControllerBehavior.ShowTransientBarsBySwipe;
            if (landscape)
                bars.Hide(WindowInsets.Type.SystemBars());
            else
                bars.Show(WindowInsets.Type.SystemBars());
        }
        root.RequestApplyInsets();
        Render();
        UpdateSubtitleOverlay(animate: false);
        UpdatePortraitList();
        if (!landscape)
            portraitList.FollowCurrent(animate: false);
        ShowControls();
        if (startedOnce && !opening)
        {
            if (landscape && keepTranslate && model is { IsSidePanelOpen: false })
                model.OpenSidePanel();
            else
                RestoreSidePanel();
        }
    }

    private void GoBack()
    {
        if (traceView?.Close() == true)
            return;
        if (translatePanelView?.DismissOverlay() == true)
            return;
        if (menu is { IsShowing: true } popup)
        {
            popup.Dismiss();
            return;
        }
        if (translateSheet is { IsOpen: true } sheet)
        {
            translatePageOpen = false;
            sheet.Hide();
            ShowControls();
            return;
        }
        if (model?.Back(false) != PlayerViewAction.ExitPlayer)
            return;
        if (!opening && orientation.BackLeavesFullScreen(landscape))
            orientation.Force(landscape: false);
        else
            _ = CloseAsync(moveToBack: fromOpenWith);
    }

    public void ToggleFullScreen()
    {
        ShowControls();
        orientation.Force(!landscape);
    }

    /// <summary>Opens or closes the panel by its own buttons; tablets remember the choice, unlike closing it with back.</summary>
    public void ToggleSidePanel()
    {
        if (model is null)
            return;
        model.ToggleSidePanel();
        if (!model.IsSidePanelOpen)
            translatePageOpen = false;
        if (!isTablet)
            return;
        var open = model.IsSidePanelOpen;
        settingsStore.Update(s => s with { Playback = s.Playback with { KeepSidePanelOpen = open } });
    }

    public void ToggleSubtitleTab()
    {
        if (model is null || opening)
            return;
        if (model.IsSidePanelOpen && !subtitlePanel.IsTranslateTab)
        {
            ToggleSidePanel();
            return;
        }
        translatePageOpen = false;
        subtitlePanel.SelectTab(SubtitlePanel.PanelTab.Subtitles);
        if (!model.IsSidePanelOpen)
        {
            model.OpenSidePanel();
            if (isTablet)
                settingsStore.Update(s => s with { Playback = s.Playback with { KeepSidePanelOpen = true } });
        }
    }

    public void ToggleTranslatePage()
    {
        if (model is null || opening)
            return;
        if (landscape && model.IsSidePanelOpen && subtitlePanel.IsTranslateTab)
        {
            ToggleSidePanel();
            return;
        }
        if (!landscape && translateSheet is { IsOpen: true })
        {
            translatePageOpen = false;
            translateSheet.Hide();
            ShowControls();
            return;
        }
        ShowTranslatePage();
    }

    public void ShowTranslatePage()
    {
        if (model is null || translatePanelView is null)
            return;
        if (opening)
        {
            pendingTranslateOpen = true;
            return;
        }
        model.Lookup?.CloseCard();
        translatePageOpen = true;
        if (landscape)
        {
            subtitlePanel.AttachTranslateView(translatePanelView);
            subtitlePanel.SelectTab(SubtitlePanel.PanelTab.Translation);
            translatePanelView.Refresh();
            if (!model.IsSidePanelOpen)
                model.OpenSidePanel();
        }
        else if (translateSheet is not null)
        {
            translateSheet.SetContent(translatePanelView);
            translatePanelView.Refresh();
            translateSheet.Show(animate: true);
        }
    }

    private void RestoreSidePanel()
    {
        if (isTablet && landscape && model is { IsSidePanelOpen: false } && settingsStore.Current.Playback.KeepSidePanelOpen)
            model.OpenSidePanel();
    }

    public override void OnWindowFocusChanged(bool hasFocus)
    {
        base.OnWindowFocusChanged(hasFocus);
        if (hasFocus && landscape)
            Window?.InsetsController?.Hide(WindowInsets.Type.SystemBars());
    }

    private void ApplyInsets(WindowInsets insets)
    {
        var cutout = insets.GetInsetsIgnoringVisibility(WindowInsets.Type.DisplayCutout());
        var system = insets.GetInsets(WindowInsets.Type.SystemBars());
        root.SetPadding(Math.Max(cutout.Left, landscape ? 0 : system.Left),
            Math.Max(cutout.Top, landscape ? 0 : system.Top),
            Math.Max(cutout.Right, landscape ? 0 : system.Right),
            Math.Max(cutout.Bottom, landscape ? 0 : system.Bottom));
    }

    public void ShowControls()
    {
        SetControlsVisible(true);
        if (!opening && menu is null && !lookupCardHost.IsOpen)
            hideTimer.Start();
    }

    private void ToggleControls()
    {
        if (opening)
            return;
        if (!isTablet && landscape && model is { IsSidePanelOpen: true })
        {
            model.ToggleSidePanel();
            return;
        }
        if (controlsVisible)
        {
            hideTimer.Stop();
            SetControlsVisible(false);
        }
        else
        {
            ShowControls();
        }
    }

    private void SetControlsVisible(bool visible)
    {
        controlsVisible = visible;
        ShowOverlay(top, visible);
        ShowOverlay(topShade, visible);
        if (landscape && !opening)
        {
            ShowOverlay(bottomShade, visible);
            ShowOverlay(landscapeControls, visible);
        }
        else
        {
            bottomShade.Animate()?.Cancel();
            bottomShade.Alpha = 0;
            bottomShade.Visibility = ViewStates.Gone;
            landscapeControls.Animate()?.Cancel();
            landscapeControls.Alpha = 0;
            landscapeControls.Visibility = ViewStates.Gone;
        }
        UpdateSubtitleOverlay(animate: true);
        UpdateSubtitleStatus();
    }

    private static void ShowOverlay(View view, bool visible)
    {
        view.Animate()?.Cancel();
        if (visible)
        {
            view.Visibility = ViewStates.Visible;
            view.Alpha = 1;
        }
        else if (view.Visibility == ViewStates.Visible)
        {
            view.Animate()!.Alpha(0).SetDuration(Motion.Standard)
                .WithEndAction(new EndFade(view));
        }
    }

    public bool TryJump()
    {
        if (engine.CanSeek)
        {
            NoteUserSeek();
            return true;
        }
        model?.ShowToastMessage("这个视频没有索引，不能跳转");
        return false;
    }

    private void NoteUserSeek()
    {
        seekGraceUntilTick = System.Environment.TickCount64 + (long)SeekSpinnerDelay.TotalMilliseconds;
        if (isBuffering && buffering.Visibility != ViewStates.Visible)
        {
            bufferingTimer.Stop();
            seekSpinnerTimer.Stop();
            seekSpinnerTimer.Start();
        }
    }

    public void OnCueJumped()
    {
        if (controlsVisible)
            ShowControls();
        if (!landscape)
            portraitList.FollowCurrent(animate: true);
        else if (model?.IsSidePanelOpen == true)
            subtitlePanel.FollowCurrent(animate: true);
    }

    private void OnDoubleTapSide(bool right)
    {
        if (opening || model is null)
            return;
        if (!TryJump())
            return;
        if (playbackSettings.DoubleTapSides == DoubleTapSides.Cue && model.HasCues)
        {
            model.Handle(new InputCommand(right ? InputAction.NextCue : InputAction.PreviousCue));
            OnCueJumped();
        }
        else
        {
            model.Handle(new InputCommand(right ? InputAction.SeekForward : InputAction.SeekBack, Amount: 10));
            if (controlsVisible)
                ShowControls();
        }
    }

    public void TogglePlay(bool showControls = true)
    {
        if (opening || model is not { ConnectionPhase: ReconnectPhase.Connected } current)
            return;

        if (engine.CurrentState.IsEnded)
        {
            if (pausePolicy.RequestPlayback())
            {
                current.SeekTo(TimeSpan.Zero);
                engine.SetPaused(false);
            }
        }
        else if (!current.IsPaused || pausePolicy.RequestPlayback())
        {
            current.Handle(new InputCommand(InputAction.TogglePlay));
        }
        if (showControls && controlsVisible)
            ShowControls();
    }

    public PillButton NewSpeedButton(bool above)
    {
        var button = new PillButton(this) { Compact = true, Tone = ButtonTone.Text };
        button.SetPadding(Dp(12), 0, Dp(12), 0);
        button.Click += (_, _) => ShowSpeedMenu(button, above);
        return button;
    }

    public static string SpeedLabel(double speed) => $"{speed.ToString("0.##", CultureInfo.InvariantCulture)}×";

    private void ShowSpeedMenu(View anchor, bool above)
    {
        var current = model!;
        var speeds = current.Speeds.ToArray();
        ShowMenu(anchor, above, speeds.Select(SpeedLabel).ToArray(), Array.IndexOf(speeds, current.Speed),
            index => current.SetSpeed(speeds[index]));
    }

    public void ShowAudioMenu(View anchor, bool above)
    {
        if (menu is not null || model is null)
            return;
        hideTimer.Stop();
        var trackMenu = new TrackMenu(this, model, opening, landscape, isTablet, () =>
        {
            menu = null;
            if (!closing)
                ShowControls();
        }, isSingleLocalFile ? RequestAddSubtitle : null);
        menu = trackMenu.Show(root, anchor, above);
    }

    private void RetrySubtitles()
    {
        if (host.SubtitleRetry is { } retry)
            retry.RetryNow();
        else
            model?.Subtitles?.Retry();
    }

    private void SubtitlesChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(PlayerSubtitles.Status) or nameof(PlayerSubtitles.LoadProgress)
            or nameof(PlayerSubtitles.FailureReason))
        {
            UpdateSubtitleStatus();
            if (args.PropertyName == nameof(PlayerSubtitles.Status))
                TrySelectPendingTrack();
        }
        if (args.PropertyName is nameof(PlayerSubtitles.CurrentLines) or nameof(PlayerSubtitles.EffectiveMode)
            or nameof(PlayerSubtitles.IsDisplayOnly) or nameof(PlayerSubtitles.Status) or nameof(PlayerSubtitles.Timeline)
            or nameof(PlayerSubtitles.IsLooping) or nameof(PlayerSubtitles.UsesOnDemandButton))
        {
            Render();
            UpdateSubtitleOverlay(animate: false);
        }
        if (args.PropertyName is nameof(PlayerSubtitles.ListItems) or nameof(PlayerSubtitles.CurrentListIndex)
            or nameof(PlayerSubtitles.CurrentListLine) or nameof(PlayerSubtitles.UsesOnDemandButton)
            or nameof(PlayerSubtitles.Status))
            UpdatePortraitList();
    }

    private void UpdatePortraitList()
    {
        if (model is null)
            return;
        var subs = model.Subtitles;
        var visible = !landscape && !opening && subs is { Status: SubtitleLoadStatus.Ready, ListItems.Count: > 0 };
        portraitList.Update(subs?.ListItems ?? [], subs?.CurrentListIndex, subtitleSettings.OriginalSize, visible,
            subtitleSettings.TranslationSize, subs?.CurrentListLine, subs?.UsesOnDemandButton == true,
            subs is { IsDisplayOnly: false, EffectiveMode: SubtitleDisplayMode.Original });
        if (landscape && model.IsSidePanelOpen)
            subtitlePanel.Update(subs, isServerMedia, opening);
    }

    private void UpdateSubtitleOverlay(bool animate)
    {
        if (model is null)
            return;
        var subs = model.Subtitles;
        subtitleOverlay.Update(subs?.CurrentLines ?? [], subtitleSettings, landscape, opening, model.Lookup,
            subs?.UsesOnDemandButton == true);
        var showPersistentStrip = landscape && !opening && !controlsVisible &&
            subtitleSettings.ShowCueStrip &&
            subtitleSettings.CueStripPlacement == CueStripPlacement.Always &&
            subs?.HasCues == true;
        persistentCueStrip.Visibility = showPersistentStrip ? ViewStates.Visible : ViewStates.Gone;
        persistentCueStrip.Refresh(showPersistentStrip && !model.IsPaused);

        if (landscape)
        {
            var offsetPx = Dp(SubtitleSizes.BottomOffset(isTablet, subtitleSettings.BottomOffset));
            var controlsBottom = landscapeControls.Height > 0 ? landscapeControls.Height + Dp(24) : Dp(ControlsClearance);
            var target = controlsVisible
                ? controlsBottom
                : showPersistentStrip
                    ? Math.Max(offsetPx, Dp(48))
                    : offsetPx;
            subtitleOverlay.MoveToBottomMargin(target, animate);
        }
        else
        {
            subtitleOverlay.MoveToBottomMargin(Dp(8), animate: false);
        }
    }

    private void UpdateSubtitleStatus()
    {
        if (model is null)
            return;
        if (landscape)
        {
            portraitStatus.Visibility = ViewStates.Gone;
            landscapeStatus.Update(model.Subtitles, isServerMedia, opening, controlsVisible);
            if (landscapeStatus.LayoutParameters is FrameLayout.LayoutParams lp)
            {
                var targetBottom = controlsVisible ? Dp(ControlsClearance) : Dp(isTablet ? 48 : 22);
                if (lp.BottomMargin != targetBottom)
                {
                    lp.BottomMargin = targetBottom;
                    landscapeStatus.LayoutParameters = lp;
                }
            }
            if (model.IsSidePanelOpen)
                subtitlePanel.Update(model.Subtitles, isServerMedia, opening);
        }
        else
        {
            landscapeStatus.Visibility = ViewStates.Gone;
            portraitStatus.Update(model.Subtitles, isServerMedia, opening, controlsVisible);
        }
    }

    private void ShowMenu(View anchor, bool above, IReadOnlyList<string> labels, int selected, Action<int> activate)
    {
        if (labels.Count == 0 || menu is not null)
            return;

        var choices = new Menu(this);
        choices.SetItems(labels, selected);
        var scroll = new ScrollView(this) { FillViewport = true, VerticalScrollBarEnabled = false };
        scroll.AddView(choices);
        var width = Math.Min(root.Width, Dp(230));
        var height = Math.Min(root.Height / 2, Dp(12 + 48 * labels.Count));
        var popup = new PopupWindow(scroll, width, height, true)
        {
            OutsideTouchable = true,
            Elevation = Dp(12)
        };
        popup.SetBackgroundDrawable(new ColorDrawable(Color.Transparent));
        popup.DismissEvent += (_, _) =>
        {
            menu = null;
            if (!closing)
                ShowControls();
        };
        choices.ItemSelected += (_, index) =>
        {
            activate(index);
            popup.Dismiss();
        };

        menu = popup;
        hideTimer.Stop();
        var anchorPosition = new int[2];
        anchor.GetLocationInWindow(anchorPosition);
        var x = Math.Clamp(anchorPosition[0], 0, Math.Max(0, root.Width - width - root.PaddingRight));
        var y = above ? anchorPosition[1] - height - Dp(6) : anchorPosition[1] + anchor.Height + Dp(6);
        popup.ShowAtLocation(root, GravityFlags.Top | GravityFlags.Left, x,
            Math.Clamp(y, 0, Math.Max(0, root.Height - height - root.PaddingBottom)));
    }

    private void ModelChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(PlayerViewModel.ConnectionPhase))
        {
            var phase = model!.ConnectionPhase;
            if (phase == ReconnectPhase.Connected && lastConnectionPhase != ReconnectPhase.Connected)
                host.SubtitleRetry?.RetryNow();
            lastConnectionPhase = phase;
            RenderConnection();
        }
        else if (args.PropertyName == nameof(PlayerViewModel.Notice))
            RenderNotice();
        else if (args.PropertyName == nameof(PlayerViewModel.IsSidePanelOpen))
        {
            ApplySidePanel();
        }
        else if (args.PropertyName == nameof(PlayerViewModel.Toast))
        {
            playerToast.Text = model?.Toast;
            playerToast.Visibility = string.IsNullOrEmpty(model?.Toast) ? ViewStates.Invisible : ViewStates.Visible;
        }
        else
            Render();
    }

    private void ApplySidePanel()
    {
        var open = landscape && model?.IsSidePanelOpen == true;
        content.SetPadding(0, 0, open ? Dp(isTablet ? 400 : 360) : 0, 0);
        landscapeControls.SetPanelOpen(open, isTablet);
        subtitlePanel.SetOpen(open, animate: true);
        if (open)
        {
            hideTimer.Stop();
            SetControlsVisible(false);
            subtitlePanel.Update(model?.Subtitles, isServerMedia, opening);
        }
    }

    private void Render()
    {
        landscapeControls.Update(model!, subtitleSettings);
        portraitControls.Update(model!, subtitleSettings);
        UpdateTranslateButtons();
    }

    private void UpdateTranslateButtons()
    {
        var panel = host.Translation?.Panel;
        var ready = !opening && model?.Subtitles is { Status: SubtitleLoadStatus.Ready };
        var text = panel?.ControlButtonText ?? "翻译 · 0%";
        var dot = panel?.Dot ?? ControlDot.None;
        landscapeControls.UpdateTranslation(text, dot, ready);
        portraitControls.UpdateTranslation(text, dot, ready);
    }

    private TextView GestureText(TextRole role, float radius)
    {
        var text = ControlHelpers.Text(this, string.Empty, role);
        text.Gravity = GravityFlags.Center;
        text.Background = ControlHelpers.Shape(this, Palette.Frosted, radius);
        text.SetPadding(Dp(18), Dp(9), Dp(18), Dp(9));
        text.Visibility = ViewStates.Invisible;
        return text;
    }

    private void ShowSeekPreview(TimeSpan? target, TimeSpan delta)
    {
        seekPreview.Visibility = target is null ? ViewStates.Invisible : ViewStates.Visible;
        if (target is { } position)
            seekPreview.Text = $"{TimeText.Format(position)}  {(delta < TimeSpan.Zero ? "−" : "+")}{TimeText.Format(delta.Duration())}";
    }

    private void ShowLevel(bool isBrightness, double level, bool final)
    {
        var indicator = isBrightness ? brightness : volume;
        var other = isBrightness ? volume : brightness;
        other.Hide();
        indicator.Show(level, final);
    }

    private void RenderNotice()
    {
        if (model?.Notice is not { } message)
            return;
        var expired = message.Kind == ServerNoticeKind.LoginExpired;
        notice.SetStatus(expired ? $"服务器“{message.ServerName}”的登录已失效"
            : "服务器离线，播放进度先记在本机，恢复后自动写回",
            expired ? Palette.Danger : Palette.Warning, expired ? "去重新登录" : null);
        notice.Visibility = ViewStates.Visible;
    }

    private void RenderConnection()
    {
        if (connectionPrompt is not null)
        {
            root.RemoveView(connectionPrompt);
            connectionPrompt = null;
        }

        var current = model!;
        if (current.ConnectionPhase != ReconnectPhase.Connected)
            UpdateBufferingSpinner(false);
        if (current.ConnectionPhase == ReconnectPhase.Reconnecting)
        {
            var card = new LinearLayout(this) { Orientation = Orientation.Vertical };
            card.SetGravity(GravityFlags.Center);
            card.SetPadding(Dp(20), Dp(16), Dp(20), Dp(16));
            card.Background = ControlHelpers.Shape(this, Palette.Frosted, Dimens.LargeRadius);
            card.AddView(new Ui.Controls.Spinner(this));
            card.AddView(ControlHelpers.Text(this, "正在重新连接…", TextRole.BodyStrong));
            card.AddView(ControlHelpers.Text(this, $"与服务器“{serverName}”的连接中断", TextRole.Caption));
            connectionPrompt = card;
            root.AddView(card, new FrameLayout.LayoutParams(-2, -2, GravityFlags.Center));
        }
        else if (current.ConnectionPhase == ReconnectPhase.ConnectionLost)
        {
            var dialog = new Ui.Controls.Dialog(this);
            dialog.SetContent("服务器连接中断", $"连不上“{serverName}”。已记下播放位置 {TimeText.Format(current.ReconnectPosition)}，下次可以从这里继续。");
            var exit = new PillButton(this) { Label = "退出播放", Tone = ButtonTone.Secondary };
            exit.Click += (_, _) => _ = CloseAsync(moveToBack: fromOpenWith);
            dialog.AddAction(exit);
            var retry = new PillButton(this) { Label = "重试" };
            retry.Click += (_, _) => current.RetryConnection();
            dialog.AddAction(retry);
            connectionPrompt = dialog;
            root.AddView(dialog, new FrameLayout.LayoutParams(-1, -1));
        }
    }

    void IObserver<PlaybackState>.OnNext(PlaybackState state)
    {
        pausePolicy.Update(state);
        UpdateBufferingSpinner(!opening && state.IsBuffering && model?.ConnectionPhase == ReconnectPhase.Connected);
        if (translatePageOpen)
            translatePanelView?.UpdatePlayhead();
    }

    private void UpdateBufferingSpinner(bool active)
    {
        isBuffering = active;
        if (!active)
        {
            bufferingTimer.Stop();
            seekSpinnerTimer.Stop();
            buffering.Visibility = ViewStates.Gone;
        }
        else if (buffering.Visibility != ViewStates.Visible && !bufferingTimer.IsRunning && !seekSpinnerTimer.IsRunning)
        {
            if (System.Environment.TickCount64 < seekGraceUntilTick)
                seekSpinnerTimer.Start();
            else
                bufferingTimer.Start();
        }
    }

    private void ShowBufferingSpinnerIfActive()
    {
        if (!closing && !opening && isBuffering && model?.ConnectionPhase == ReconnectPhase.Connected)
            buffering.Visibility = ViewStates.Visible;
    }
    void IObserver<PlaybackState>.OnError(Exception error) { }
    void IObserver<PlaybackState>.OnCompleted() { }

    private void ShowError(string message)
    {
        if (closing || errorShown)
            return;
        errorShown = true;

        var dialog = new Ui.Controls.Dialog(this);
        dialog.SetContent(message, string.Empty);
        var ok = new PillButton(this) { Label = "确定" };
        ok.Click += (_, _) => _ = CloseAsync(moveToBack: fromOpenWith);
        dialog.AddAction(ok);
        root.AddView(dialog, new FrameLayout.LayoutParams(-1, -1));
    }

    private async Task GoToLibrarySettingsAsync()
    {
        await CloseAsync(moveToBack: false);
        using var intent = new Intent(this, typeof(MainActivity));
        intent.AddFlags(ActivityFlags.ClearTop | ActivityFlags.SingleTop);
        intent.PutExtra("open_media_settings", true);
        StartActivity(intent);
    }

    private async Task CloseAsync(bool moveToBack = false)
    {
        if (closing)
            return;
        closing = true;
        pausePolicy?.Stop();
        try
        {
            if (host.Engine == engine)
                await host.CloseAsync();
        }
        finally
        {
            if (moveToBack)
                MoveTaskToBack(true);
            Finish();
        }
    }

    private IEnumerable<WordTextView> VisibleWordViews()
    {
        foreach (var view in subtitleOverlay.WordViews)
            yield return view;
        if (!landscape && portraitList.CurrentWordView is { } listWordView)
            yield return listWordView;
    }

    internal bool OpenWord(WordRef word) => OpenWord(word, 0);

    internal bool OpenWord(WordRef word, long eventTimeMs)
    {
        if (opening || model?.Lookup is not { } lookup)
            return false;
        if (lookup.Availability != LexiconAvailability.Ready)
        {
            model.ShowToastMessage(string.IsNullOrEmpty(lookup.UnavailableText)
                ? (lookup.Availability == LexiconAvailability.Preparing ? AndroidLexicon.PreparingText : AndroidLexicon.FailedText)
                : lookup.UnavailableText);
            return true;
        }
        if (lookup.IsCardFor(word))
        {
            lookup.CloseCard();
            return true;
        }
        if (eventTimeMs > 0)
            lookupCardHost.RecordTapTime(eventTimeMs);
        return lookup.OpenAt(word);
    }

    private int? GetSubtitleTopInWindow()
    {
        if (subtitleOverlay.Visibility != ViewStates.Visible || subtitleOverlay.Height <= 0)
            return null;
        var loc = new int[2];
        subtitleOverlay.GetLocationInWindow(loc);
        return loc[1];
    }

#if CINEGLOSS_SELFTEST
    internal CursorBox? GetWordBoxForSelfTest(WordRef word) =>
        wordTapResolver.BoxOf(new WordSpan(word.CueIndex, word.WordIndex, word.WordIndex));

    internal void HideControlsForSelfTest()
    {
        hideTimer.Stop();
        SetControlsVisible(false);
    }

    internal bool IsLandscapeForSelfTest => landscape;
#endif

    private void LookupChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(PlayerLookup.Card))
        {
            var card = model?.Lookup?.Card;
            if (card is not null)
            {
                hideTimer.Stop();
                lookupCardHost.Show(card, landscape);
            }
            else
            {
                lookupCardHost.Hide();
                if (!opening && menu is null && controlsVisible)
                    hideTimer.Start();
            }
            RefreshWordDecorations();
        }
    }

    private void LookupMarksChanged(object? sender, EventArgs args) => RefreshWordDecorations();

    private void RefreshWordDecorations()
    {
        subtitleOverlay.RefreshDecorations(model?.Lookup);
        portraitList.RefreshDecorations();
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        NotificationPermission.OnResult(this, requestCode, permissions, grantResults);
    }

    private void RequestAddSubtitle()
    {
        if (!DocumentPicks.PickSubtitle(this))
            model?.ShowToastMessage("打不开系统的文件选择界面");
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
#pragma warning disable CS0618
        base.OnActivityResult(requestCode, resultCode, data);
#pragma warning restore CS0618
        if (subtitleExport?.HandleResult(requestCode, resultCode, data) == true)
            return;

        if (requestCode == DocumentPicks.AddSubtitle && resultCode == Result.Ok && data?.Data is { } uri &&
            host.Session is { } session && model?.Subtitles is { } subs)
        {
            _ = MainApplication.Services.Get<LocalMediaActions>().AddSubtitleAsync(
                this, session.MediaId, uri, subs, msg => model?.ShowToastMessage(msg));
        }
    }

    protected override void OnDestroy()
    {
        closing = true;
#if CINEGLOSS_SELFTEST
        if (ReferenceEquals(CurrentInstance, this))
            CurrentInstance = null;
#endif
        if (model is not null)
        {
            playbackSubscription?.Dispose();
            pausePolicy.Dispose();
            gestures.Release();
            brightness.Release();
            volume.Release();
            openingView.Release();
            traceView?.Release();
            translatePanelView?.Release();
            if (model.Lookup is { } lookup)
            {
                lookup.PropertyChanged -= LookupChanged;
                lookup.MarksChanged -= LookupMarksChanged;
            }
            if (model.Subtitles is { } subs)
                subs.PropertyChanged -= SubtitlesChanged;
            model.PropertyChanged -= ModelChanged;
            engine.Failed -= ShowError;
            engine.LoopSeeking -= NoteUserSeek;
            engine.VideoSizeChanged -= video.SetVideoSize;
            menu?.Dismiss();
            hideTimer.Dispose();
            bufferingTimer.Dispose();
            seekSpinnerTimer.Dispose();
            orientation.Stop();
            orientation.Dispose();
            video.Release();
            OnBackInvokedDispatcher!.UnregisterOnBackInvokedCallback(back);
            back.Dispose();
        }
        base.OnDestroy();
    }

    private int Dp(float size) => Dimens.Dp(this, size);

    private View Shade(bool top) => new(this)
    {
        Background = ShadeDrawable(top),
        ImportantForAccessibility = ImportantForAccessibility.No
    };

    private static GradientDrawable ShadeDrawable(bool top) => new(
        GradientDrawable.Orientation.TopBottom, top
            ? [Color.Argb(166, 0, 0, 0), Color.Transparent]
            : [Color.Transparent, Color.Argb(153, 0, 0, 0)]);

    private sealed class InsetsListener(PlayerActivity activity) : Java.Lang.Object, View.IOnApplyWindowInsetsListener
    {
        public WindowInsets OnApplyWindowInsets(View view, WindowInsets insets)
        {
            activity.ApplyInsets(insets);
            return insets;
        }
    }

    private sealed class EndFade(View target) : Java.Lang.Object, Java.Lang.IRunnable
    {
        public void Run() => target.Visibility = ViewStates.Invisible;
    }

    private sealed class BackCallback(Action action) : Java.Lang.Object, IOnBackInvokedCallback
    {
        public void OnBackInvoked() => action();
    }
}
