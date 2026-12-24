using CineGloss.Core.MediaServers;
using CineGloss.Infrastructure.MediaServers;
using System.ComponentModel;
using System.Globalization;
using CineGloss.App.Windows.Controls;
using CineGloss.App.Windows.Input;
using CineGloss.App.Windows.Themes;
using CineGloss.Core.Input;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Shell;
using CineGloss.Presentation.Text;
using CineGloss.Presentation.Threading;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.System;
using CoreVirtualKeyStates = Windows.UI.Core.CoreVirtualKeyStates;
using System.Diagnostics;
using System.Text.Json;
using CineGloss.App.Windows.Video;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Infrastructure.Mpv;
using CineGloss.Infrastructure.Storage;
using CineGloss.Presentation.Navigation;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Player.Lookup;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Player.Translation;
using CineGloss.Presentation.Player.Translation.Trace;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Windows.Foundation;
using Windows.UI;

namespace CineGloss.App.Windows.Pages;

public sealed partial class PlayerPage : Page
{
    private IPlaybackReporter? serverReporter;
    private EventHandler<ServerNotice>? serverNoticeHandler;
    private ServerNoticeViewModel? serverNotices;
    private ContentDialog? reconnectDialog;
    private string? serverName;
    private static readonly SolidColorBrush SegDoneBrush = new(Color.FromArgb(0xB3, 0x3C, 0xCF, 0x7F));
    private static readonly SolidColorBrush SegActiveBrush = new(Color.FromArgb(0xFF, 0x4C, 0x7D, 0xFF));
    private static readonly SolidColorBrush SegFailedBrush = new(Color.FromArgb(0xFF, 0xFF, 0x6B, 0x6B));

    private PlayerSession? session;
    private MpvPlaybackEngine? engine;
    private IDisposable? audioObservation;
    private CancellationTokenSource? audioRetry;
    private SwapChainBinder? binder;
    private EngineSubtitleLift? subtitleLift;
    private readonly SubtitleShiftLock shiftLock = new(controlsVisible: true);
    private ISettingsStore? settingsStore;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? translationLeaveTimer;
    private int? pointedTranslationCue;
    private WindowDisplayMonitor? displayMonitor;
    private DisplayKind? appliedDisplayKind;
    private IDisposable? startupObservation;
    private Task? closing;
    private PlayerViewModel? viewModel;
    private PlayerTranslations? playerTranslations;
    private PlayerReference? playerReference;
    private TranslationPanelViewModel? translationPanel;
    private TranslationModelChoice? modelChoice;
    private TranslationQueue? translationQueue;
    private int? lastReportedCue;
    private TranslationJobKey? lastReportedTrack;
    private FlyoutBase? openFlyout;
    private Storyboard? controlsAnimation;
    private bool syncingVolume;
    private bool seeking;
    private bool controlsVisible = true;
    private bool pointerInRoot;
    private Point lastPointerInRoot;
    private LookupCard? displayedCard;
    private long cardOpenStamp;
    private int cardLogCount;
    private IAppLog? appLog;
    private bool pausedByTraceOverlay;
    private UIElement? traceReturnFocus;
    private bool closingForExit;

    private static MainWindow HostWindow => ((App)Application.Current).MainWindow;
    private static bool IsFullScreen => HostWindow.AppWindow.Presenter.Kind == AppWindowPresenterKind.FullScreen;

    public PlayerPage()
    {
        InitializeComponent();
        shiftLock.Changed += OnShiftLockChanged;
        CueStrip.CueClicked += OnCueStripClicked;
        ModeSwitch.Items = ["原文", "双语", "译文"];
        ModeSwitch.SelectionChanged += OnModeSwitchChanged;
        SidePanel.CloseRequested += (_, _) => viewModel?.ToggleSidePanel();
        StageCueStrip.CueClicked += OnCueStripClicked;
        foreach (var flyout in new FlyoutBase[] { AudioMenu, SpeedMenu, VolumeFlyout })
        {
            flyout.ShouldConstrainToRootBounds = true;
            FocusDriver.Track(flyout);
            flyout.Opened += OnPlayerFlyoutOpened;
        }
        PlayerRoot.AddHandler(PointerEnteredEvent, new PointerEventHandler(OnPointerActivity), true);
        PlayerRoot.AddHandler(PointerMovedEvent, new PointerEventHandler(OnPointerActivity), true);
        PlayerRoot.AddHandler(PointerPressedEvent, new PointerEventHandler(OnPointerPressedActivity), true);
        Progress.AddHandler(PointerPressedEvent, new PointerEventHandler(OnProgressPressed), true);
        Progress.AddHandler(PointerReleasedEvent, new PointerEventHandler(OnProgressReleased), true);
        Progress.AddHandler(PointerCaptureLostEvent, new PointerEventHandler(OnProgressReleased), true);
        SubtitlesView.WordBoxesChanged += OnWordBoxesChanged;
        SubtitlesView.Shifted += OnSubtitlesShifted;
        CardView.SizeChanged += OnCardViewSizeChanged;
        CardView.LayoutUpdated += OnCardViewLayoutUpdated;
        CardView.CardPointerEntered += OnCardPointerEntered;
        CardView.CardPointerExited += OnCardPointerExited;
    }

    internal UIElement TitleBarElement => PlayerTitleBar;

    protected override void OnNavigatedTo(NavigationEventArgs e) => session = (PlayerSession)e.Parameter;

    private async void OnRootLoaded(object sender, RoutedEventArgs e)
    {
        if (session is not null)
            await FocusManager.TryFocusAsync(PlayerRoot, FocusState.Programmatic);
    }

    // Clicking the video hits no focusable control, so WinUI hands focus to the window's root ScrollViewer,
    // outside this page, and the page stops receiving keys. Keep focus on the page instead.
    // Flyouts and dialogs live in popups, not ancestors, so they still take focus.
    private void OnRootLosingFocus(UIElement sender, LosingFocusEventArgs e)
    {
        if (e.NewFocusedElement is DependencyObject next && IsAncestorOfRoot(next))
            e.TrySetNewFocusedElement(PlayerRoot);
    }

    private bool IsAncestorOfRoot(DependencyObject element)
    {
        for (var parent = VisualTreeHelper.GetParent(PlayerRoot); parent is not null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent == element)
                return true;
        }
        return false;
    }

    private void OnPanelLoaded(object sender, RoutedEventArgs e)
    {
        SubtitlesView.SetMaxWidth(VideoPanel.ActualWidth);
        StartIfReady();
    }

    private void OnPanelSizeChanged(object sender, SizeChangedEventArgs e)
    {
        SubtitlesView.SetMaxWidth(VideoPanel.ActualWidth);
        StartIfReady();
    }

    private async void StartIfReady()
    {
        if (session is not { } opening || engine is not null || !VideoPanel.IsLoaded || VideoPanel.ActualWidth <= 0 || VideoPanel.ActualHeight <= 0)
            return;

        var app = (App)Application.Current;
        var services = app.Services.Provider;
        var log = services.GetRequiredService<IAppLog>();
        appLog = log;
        var (width, height) = SwapChainBinder.PixelSize(VideoPanel);
        displayMonitor = new WindowDisplayMonitor(app.MainWindow);
        settingsStore = services.GetRequiredService<ISettingsStore>();
        settingsStore.Changed += OnSubtitleSettingsChanged;
        settingsStore.Changed += OnDisplaySettingsChanged;
        var settings = settingsStore.Current.Playback;
        var display = displayMonitor.Current;
        var devices = services.GetRequiredService<IAudioDeviceCatalog>().List();
        var audioOptions = MpvAudioOptions.Create(settings, devices);
        var mpvLog = CreateMpvLog(services);
        var mpvLogLevel = Environment.GetEnvironmentVariable("CINEGLOSS_MPV_LOG_LEVEL");
        var active = new MpvPlaybackEngine(WindowsMpvOptions.Create(width, height, display.Hdr,
            settings.DisplayKindOf(display.Id), audioOptions), mpvLog,
            mpvLog is not null && mpvLogLevel is "v" or "debug" ? mpvLogLevel : "warn");
        engine = active;
        binder = new SwapChainBinder(VideoPanel, active, DispatcherQueue);
        subtitleLift = new EngineSubtitleLift(VideoPanel, Controls, active, DispatcherQueue, controlsVisible);
        displayMonitor.Changed += OnDisplayChanged;
        ApplyDisplay(display);

        var queue = DispatcherQueue;
        var startup = new StartupObserver(elapsedMs => queue.TryEnqueue(() =>
        {
            if (engine != active)
                return;
            startupObservation?.Dispose();
            startupObservation = null;
            LogStartup(log, active, elapsedMs);
        }));
        startupObservation = active.State.Subscribe(startup);
        audioObservation = active.State.Subscribe(new AudioObserver(output => queue.TryEnqueue(() =>
        {
            if (engine == active)
                log.Write("audio.output", FormattableString.Invariant($"format={output.Format} channels={output.ChannelCount} spdif={settings.AudioPassthrough}"));
        })));
        var timers = services.GetRequiredService<ITimerFactory>();
        var uiDispatcher = services.GetRequiredService<IUiDispatcher>();
        var clock = services.GetRequiredService<IClock>();
        serverNotices = services.GetRequiredService<ServerNoticeViewModel>();
        serverNotices.PropertyChanged += OnServerNoticeChanged;
        RenderServerNotices();
        ServerReconnectMonitor? reconnect = null;
        if (opening.Source is ServerVideoSource remote)
        {
            var info = services.GetRequiredService<IMediaServerRepository>().Find(remote.Media.ServerRowId);
            serverName = info?.Name ?? "媒体服务器";
            var item = services.GetRequiredService<IMediaItemRepository>().Find(opening.MediaId);
            var detail = item?.Binding is { } binding
                ? services.GetRequiredService<ILibraryRepository>().GetTitle(binding.TitleId)
                : null;
            var tech = detail?.Files.FirstOrDefault(file => file.MediaId == opening.MediaId)?.Tech;
            SidePanel.SetSource($"{serverName} · {remote.Connection.Kind}", MediaTechText.OriginalServerFile(tech));
            reconnect = new(ct => remote.Client.PingAsync(remote.Connection, ct), timers, clock);
            serverReporter = services.GetRequiredService<IPlaybackReporter>();
            serverNoticeHandler = (_, notice) =>
            {
                if (notice.ServerRowId == remote.Media.ServerRowId)
                    uiDispatcher.Post(() => { if (viewModel is { } player) player.Notice = notice; });
            };
            serverReporter.Notice += serverNoticeHandler;
        }
        var tracker = new WatchProgressTracker(opening.MediaId, services.GetRequiredService<IWatchHistoryRepository>(),
            services.GetRequiredService<ISettingsStore>(), clock, timers, serverReporter);
        var subtitleSource = services.GetRequiredService<ISubtitleSourceFactory>().Create(opening.Source, opening.MediaId);
        var clockWatch = Stopwatch.StartNew();
        var translationQueue = services.GetRequiredService<TranslationQueue>();
        this.translationQueue = translationQueue;
        var translations = new PlayerTranslations(opening.MediaId, translationQueue, uiDispatcher,
            services.GetRequiredService<IMediaItemRepository>());
        playerTranslations = translations;
        var reference = new PlayerReference(opening.MediaId, services.GetRequiredService<IReferenceChoiceRepository>(),
            translationQueue, translations, uiDispatcher);
        playerReference = reference;
        var reveal = new LineTranslationReveal(settingsStore);
        var subtitles = new PlayerSubtitles(opening, subtitleSource, services.GetRequiredService<SubtitleLoader>(),
            active, uiDispatcher, log, services.GetRequiredService<ISubtitleChoiceRepository>(),
            settingsStore, timers, () => clockWatch.Elapsed, translations, reveal, reference);
        var lookup = new PlayerLookup(services.GetRequiredService<LexiconHandle>().Lexicon, settingsStore, active, timers,
            translations.ResultFor, () => translations.Glossary);
        translations.Changed += OnTranslationsChanged;
        var panelVm = new TranslationPanelViewModel(
            translationQueue,
            translations,
            retranslate => translations.CreateRequest(opening.Title, subtitles.CurrentListIndex ?? 0, retranslate),
            uiDispatcher,
            services.GetRequiredService<CineGloss.Core.Translation.Tracing.IRequestTraceStore>());
        translationPanel = panelVm;
        panelVm.PropertyChanged += OnTranslationPanelChanged;
        SidePanel.TranslationPanel.Bind(panelVm);
        SidePanel.TranslationPanel.BindSubtitles(subtitles);
        SidePanel.TranslationPanel.BindReference(reference);
        var choice = new TranslationModelChoice(settingsStore, translationQueue,
            services.GetRequiredService<IModelCatalog>(), uiDispatcher);
        modelChoice = choice;
        choice.PropertyChanged += OnModelChoiceChanged;
        SidePanel.TranslationPanel.BindModelChoice(choice);
        SidePanel.TranslationPanel.GoToSettingsRequested += OnGoToSettingsRequested;
        SidePanel.TranslationPanel.RetranslateRequested += OnRetranslateRequested;
        SidePanel.TranslationPanel.ToastRequested += OnPanelToastRequested;
        SidePanel.TranslationPanel.TraceRequested += OnTraceRequested;
        TraceOverlay.Closed += OnTraceOverlayClosed;
        var cursor = AttachGamepadCursor(lookup, settingsStore);
        viewModel = new PlayerViewModel(opening, active, uiDispatcher, timers, tracker, subtitles, lookup, cursor, reconnect);
        if (opening.OpenTranslationPanel)
        {
            SidePanel.ShowTranslationTab();
            viewModel.OpenSidePanel();
        }
        viewModel.Focus.PropertyChanged += OnPlayerFocusChanged;
        viewModel.PropertyChanged += OnViewModelChanged;
        subtitles.PropertyChanged += OnViewModelChanged;
        lookup.PropertyChanged += OnLookupPropertyChanged;
        lookup.MarksChanged += OnLookupMarksChanged;
        SubtitlesView.SetMarkProvider(line => lookup.ForLine(line)?.Marks);
        SubtitlesView.SetStyle(subtitles.Style);
        SubtitlesView.SetMaxWidth(VideoPanel.ActualWidth);
        UpdateView();
        PlayerRoot.Focus(FocusState.Programmatic);

        try
        {
            subtitles.Start();
            startup.Begin();
            await viewModel.OpenAsync(CancellationToken.None);
            if (settings.AudioPassthrough && engine == active)
            {
                using var retry = new CancellationTokenSource();
                audioRetry = retry;
                try { await active.RetryStalledAudioWithPcmAsync(opening.Source, opening.StartAt, retry.Token); }
                catch (OperationCanceledException) when (retry.IsCancellationRequested) { }
                finally { audioRetry = null; }
            }
        }
        catch (PlaybackOpenException error) when (engine == active)
        {
            var reason = error.Message.Replace(opening.Source.Identity.Path, "<file>", StringComparison.OrdinalIgnoreCase);
            log.Write("playback.failed", $"reason={reason}");
            var dialog = new ContentDialog
            {
                Title = "无法播放这个文件", Content = error.Message, CloseButtonText = "确定",
                CloseButtonStyle = (Style)Application.Current.Resources["CgPrimaryButtonStyle"],
                Background = Palette.Brush("CgOverlayBrush"), XamlRoot = XamlRoot
            };
            await dialog.ShowAsync();
            if (engine == active)
                HostWindow.Navigator.GoBack();
        }
        catch (PlaybackOpenException) when (engine != active) { }
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayerViewModel.ConnectionPhase) && viewModel is { } player)
            _ = RenderReconnectAsync(player);
        if (e.PropertyName == nameof(PlayerViewModel.Notice))
            RenderServerNotices();
        UpdateView();
    }

    private void OnServerNoticeChanged(object? sender, PropertyChangedEventArgs e) => RenderServerNotices();

    private void RenderServerNotices()
    {
        ServerBanner.Message = serverNotices?.ExpiredText ?? "";
        ServerBanner.IsOpen = serverNotices?.ExpiredText is not null;
        var progress = ServerNoticeViewModel.ProgressText(viewModel?.Notice);
        ProgressDeferredBanner.Message = progress ?? "";
        ProgressDeferredBanner.IsOpen = progress is not null;
    }

    private void OnServerRelogin(object sender, RoutedEventArgs e)
    {
        var host = HostWindow;
        if (host.AppWindow.Presenter.Kind == AppWindowPresenterKind.FullScreen)
            ToggleFullscreen();
        host.Navigator.GoBack();
        ((App)Application.Current).OpenLibrarySettings();
    }

    private async Task RenderReconnectAsync(PlayerViewModel player)
    {
        var reconnecting = player.ConnectionPhase == ReconnectPhase.Reconnecting;
        ReconnectOverlay.Visibility = reconnecting ? Visibility.Visible : Visibility.Collapsed;
        ReconnectRing.IsActive = reconnecting;
        ReconnectText.Text = $"与服务器‘{serverName}’的连接中断";
        if (player.ConnectionPhase == ReconnectPhase.Connected && player.Notice?.Kind == ServerNoticeKind.ProgressDeferred)
            player.Notice = null;
        if (player.ConnectionPhase != ReconnectPhase.ConnectionLost || reconnectDialog is not null || XamlRoot is null)
            return;

        var dialog = new ContentDialog
        {
            Title = "服务器连接中断",
            Content = $"连不上‘{serverName}’。已记下播放位置 {TimeText.Format(player.ReconnectPosition)}，下次可以从这里继续。",
            PrimaryButtonText = "重试", CloseButtonText = "退出播放", DefaultButton = ContentDialogButton.Primary,
            Background = Palette.Brush("CgOverlayBrush"),
            XamlRoot = XamlRoot
        };
        reconnectDialog = dialog;
        ContentDialogResult result;
        try { result = await dialog.ShowAsync(); }
        finally { reconnectDialog = null; }
        if (viewModel != player)
            return;
        if (result == ContentDialogResult.Primary)
            player.RetryConnection();
        else
            ApplyAction(PlayerViewAction.ExitPlayer);
    }

    private void OnModelChoiceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TranslationModelChoice.Model) or nameof(TranslationModelChoice.ReasoningEffort))
            playerTranslations?.Reload();
    }

    private void UpdateView()
    {
        if (viewModel is not { } vm)
            return;
        TitleText.Text = vm.Title;
        PlayIcon.Kind = vm.IsPaused ? "play" : "pause";
        PrevCueButton.IsEnabled = vm.HasCues;
        NextCueButton.IsEnabled = vm.HasCues;
        TimeLabel.Text = vm.PositionText;
        RemainingLabel.Text = vm.RemainingText;
        SpeedText.Text = $"{(vm.Speed > 0 ? vm.Speed : 1).ToString("0.0#", CultureInfo.InvariantCulture)}×";
        AudioButton.IsEnabled = vm.AudioTracks.Count > 0 || vm.Subtitles is not null;
        Progress.IsEnabled = vm.Duration > TimeSpan.Zero;
        Progress.Maximum = Math.Max(1, vm.Duration.TotalSeconds);
        playerTranslations?.SetDuration(vm.Duration);
        SidePanel.TranslationPanel.SetPlayhead(vm.Duration > TimeSpan.Zero ? vm.Position / vm.Duration : null);
        if (!seeking)
            Progress.Value = vm.Position.TotalSeconds;
        syncingVolume = true;
        VolumeSlider.Value = vm.Volume;
        InlineVolume.Value = vm.Volume;
        VolumeIcon.Kind = vm.Volume <= 0 ? "volOff" : "vol";
        syncingVolume = false;
        ToastText.Text = vm.Toast ?? "";
        ToastPanel.Visibility = vm.Toast is null ? Visibility.Collapsed : Visibility.Visible;
        SidePanel.Visibility = vm.IsSidePanelOpen ? Visibility.Visible : Visibility.Collapsed;
        if (vm.IsSidePanelOpen)
            PanelIcon.Foreground = Themes.Palette.Brush("CgAccentBrush");
        else
            PanelIcon.ClearValue(ForegroundProperty);
        ModeSwitch.IsEnabled = vm.Subtitles is { IsOriginalAssStyle: false, IsDisplayOnly: false };
        if (vm.Subtitles is { } subs)
        {
            ModeSwitch.SelectedIndex = subs.EffectiveMode switch
            {
                SubtitleDisplayMode.Bilingual => 1,
                SubtitleDisplayMode.Translation => 2,
                _ => 0
            };
            SubtitlesView.SetStyle(subs.Style);
            SubtitlesView.SetLines(subs.CurrentLines);
            SubtitlesView.SetStatus(subs.StatusText);
            UpdateCueStrips();
            SidePanel.SetItems(subs.ListItems);
            SidePanel.SetCurrentIndex(subs.CurrentListIndex);
            translationPanel?.SetCurrentCue(subs.CurrentListIndex);
            if (subs.CurrentListIndex is { } cueIdx && playerTranslations?.Key is { } key &&
                (key != lastReportedTrack || lastReportedCue is null || Math.Abs(cueIdx - lastReportedCue.Value) > 1))
            {
                lastReportedTrack = key;
                lastReportedCue = cueIdx;
                translationQueue?.UpdatePosition(key, cueIdx);
            }
        }
        UpdateTranslationControls();
        UpdateVisibility(vm.AreControlsVisible);
        UpdateRevealButton();
    }

    private void OnTranslationPanelChanged(object? sender, PropertyChangedEventArgs e) => UpdateTranslationControls();

    private void UpdateTranslationControls()
    {
        if (translationPanel is not { } panel)
            return;
        TranslateButtonText.Text = panel.ControlButtonText;
        TranslateDot.Visibility = panel.Dot == ControlDot.None ? Visibility.Collapsed : Visibility.Visible;
        if (panel.Dot == ControlDot.Running)
            TranslateDot.Fill = SegActiveBrush;
        else if (panel.Dot == ControlDot.Waiting)
            TranslateDot.Fill = Palette.Brush("CgWarningBrush");
        else if (panel.Dot == ControlDot.Done)
            TranslateDot.Fill = SegDoneBrush;
        else if (panel.Dot == ControlDot.Failed)
            TranslateDot.Fill = SegFailedBrush;
    }

    private bool cueStripRendering;

    /// <summary>Shows the cue strip in the control bar, and at the bottom of the video when it is set to stay on screen.</summary>
    private void UpdateCueStrips()
    {
        var style = settingsStore?.Current.Subtitle;
        var show = style is { ShowCueStrip: true } && viewModel?.Subtitles is { HasCues: true, IsOriginalAssStyle: false };
        var onStage = show && style!.CueStripPlacement == CueStripPlacement.Always && !controlsVisible;
        CueStrip.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        StageCueStrip.Visibility = onStage ? Visibility.Visible : Visibility.Collapsed;
        SubtitlesView.SetExtraBottom(onStage ? 25 : 0);

        var render = show && (controlsVisible || onStage);
        if (render == cueStripRendering)
            return;
        cueStripRendering = render;
        if (render)
            CompositionTarget.Rendering += OnCueStripRendering;
        else
            CompositionTarget.Rendering -= OnCueStripRendering;
    }

    private void OnCueStripRendering(object? sender, object e)
    {
        if (viewModel?.Subtitles is not { Timeline: { } timeline } subtitles)
            return;
        var segments = CueStripWindow.Build(timeline.Cues, subtitles.Position, CueStripWindow.HalfSpan);
        if (StageCueStrip.Visibility == Visibility.Visible)
            StageCueStrip.Update(segments);
        else
            CueStrip.Update(segments);
    }

    private void OnCueStripClicked(int cueIndex) => viewModel?.JumpToCue(cueIndex);

    private void OnSubtitleSettingsChanged(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(() =>
    {
        UpdateCueStrips();
        UpdateRevealButton();
    });

    private void OnTranslateButtonClick(object sender, RoutedEventArgs e)
    {
        SidePanel.ShowTranslationTab();
        viewModel?.OpenSidePanel();
        if (viewModel?.Focus.Area == PlayerFocusArea.Panel && HostWindow.Gamepad.LastInputWasGamepad)
            SidePanel.FocusCurrentTab();
    }

    private void OnPanelToastRequested(string message) => viewModel?.ShowToastMessage(message);

    private void OnTraceRequested(TraceTarget target, UIElement returnFocus)
    {
        if (TraceOverlay.IsOpen)
            return;
        var services = ((App)Application.Current).Services.Provider;
        var store = services.GetRequiredService<CineGloss.Core.Translation.Tracing.IRequestTraceStore>();
        pausedByTraceOverlay = viewModel?.PauseForOverlay() ?? false;
        traceReturnFocus = returnFocus;
        _ = TraceOverlay.OpenAsync(new RequestTraceViewModel(store), target, returnFocus);
    }

    private void OnTraceOverlayClosed(object? sender, EventArgs e)
    {
        if (closingForExit)
            return;
        var shouldResume = pausedByTraceOverlay;
        pausedByTraceOverlay = false;
        var returnFocus = traceReturnFocus;
        traceReturnFocus = null;
        viewModel?.ResumeAfterOverlay(shouldResume);
        if (returnFocus is Control control)
            control.Focus(FocusState.Programmatic);
    }

    private void OnGoToSettingsRequested(object? sender, EventArgs e)
    {
        var host = HostWindow;
        if (host.AppWindow.Presenter.Kind == AppWindowPresenterKind.FullScreen)
            ToggleFullscreen();
        host.Navigator.GoBack();
        host.Navigator.Navigate(PageKey.Settings, true);
    }

    private async void OnRetranslateRequested(object? sender, EventArgs e)
    {
        if (translationPanel is not { } panel || panel.CreateRetranslateRequest() is not { } request)
            return;
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = ElementTheme.Dark,
            Background = Palette.Brush("CgOverlayBrush"),
            Title = "重新翻译这条字幕轨？",
            Content = panel.RetranslateConfirmText,
            PrimaryButtonText = "重新翻译",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            await SidePanel.TranslationPanel.StartWithSearchConsentAsync(request);
    }

    private void UpdateVisibility(bool visible)
    {
        if (visible == controlsVisible)
            return;
        controlsVisible = visible;
        controlsAnimation?.Stop();
        controlsAnimation = null;
        if (Themes.Motion.IsReduced)
        {
            foreach (var element in new[] { Header, Controls })
            {
                element.Opacity = visible ? 1 : 0;
                element.IsHitTestVisible = visible;
            }
            ControlsShift.Y = 0;
        }
        else
        {
            var next = new Storyboard();
            foreach (var element in new[] { Header, Controls })
            {
                var fade = new DoubleAnimation
                {
                    From = element.Opacity,
                    To = visible ? 1 : 0,
                    Duration = new Duration(TimeSpan.FromMilliseconds(200))
                };
                Storyboard.SetTarget(fade, element);
                Storyboard.SetTargetProperty(fade, nameof(Opacity));
                next.Children.Add(fade);
                element.IsHitTestVisible = visible;
            }
            // UX-VIS-10: the control card rises 10px as it fades in.
            var rise = new DoubleAnimation
            {
                From = visible ? 10 : ControlsShift.Y,
                To = visible ? 0 : 10,
                Duration = new Duration(TimeSpan.FromMilliseconds(200)),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            Storyboard.SetTarget(rise, ControlsShift);
            Storyboard.SetTargetProperty(rise, "Y");
            next.Children.Add(rise);
            controlsAnimation = next;
            next.Begin();
        }
        shiftLock.SetControlsVisible(visible);
        UpdateCueStrips();
        // What counts as "on the controls" for the gamepad cursor depends on whether they are shown.
        UpdateGamepadControlsHover();
    }

    private void OnShiftLockChanged(object? sender, EventArgs e)
    {
        SubtitlesView.SetControlsVisible(shiftLock.Raised);
        subtitleLift?.SetControlsVisible(shiftLock.Raised);
    }

    /// <summary>Whether a point in <see cref="PlayerRoot"/> coordinates lies in the subtitle area.</summary>
    private bool InSubtitleArea(Point inPlayerRoot)
    {
        if (SubtitlesView.InteractionBounds is not { } bounds)
            return false;
        try
        {
            return bounds.Contains(PlayerRoot.TransformToVisual(SubtitlesView.WordRoot).TransformPoint(inPlayerRoot));
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>The bands where moving brings hidden controls back, in <see cref="PlayerRoot"/> coordinates.</summary>
    private RevealBands CurrentRevealBands()
    {
        try
        {
            var stage = VideoStage.TransformToVisual(PlayerRoot).TransformBounds(new Rect(0, 0, VideoStage.ActualWidth, VideoStage.ActualHeight));
            return ControlsRevealBands.ForStage(stage.Top, stage.Bottom);
        }
        catch (ArgumentException)
        {
            return new(double.NegativeInfinity, double.PositiveInfinity);
        }
    }

    private void OnPointerActivity(object sender, PointerRoutedEventArgs e) => HandlePointer(e, pressed: false);

    private void OnPointerPressedActivity(object sender, PointerRoutedEventArgs e) => HandlePointer(e, pressed: true);

    private void HandlePointer(PointerRoutedEventArgs e, bool pressed) => HandlePointerAt(e.GetCurrentPoint(PlayerRoot).Position, pressed);

    private void HandlePointerAt(Point inPlayerRoot, bool pressed)
    {
        HostWindow.Gamepad.MarkOtherInput();
        gamepadCursor?.Hide();
        pointerInRoot = true;
        lastPointerInRoot = inPlayerRoot;
        var inSubtitles = InSubtitleArea(lastPointerInRoot);
        shiftLock.SetPointerInside(inSubtitles);
        // Moving over the subtitles, or toward them while the bar is hidden, is reading; a click still asks for the controls.
        if (pressed || ControlsRevealBands.PointerMoveReveals(controlsVisible, inSubtitles, lastPointerInRoot.Y, CurrentRevealBands()))
            viewModel?.ReportActivity();
        UpdateHover();
    }

    private void OnRootPointerExited(object sender, PointerRoutedEventArgs e) => PointerLeftRoot();

    private void PointerLeftRoot()
    {
        pointerInRoot = false;
        shiftLock.SetPointerInside(false);
        viewModel?.Lookup?.PointerAt(null);
        RevealLineButton.Visibility = Visibility.Collapsed;
    }

    private void OnVideoStageSizeChanged(object sender, SizeChangedEventArgs e)
    {
        gamepadCursor?.SetArea(e.NewSize.Width, e.NewSize.Height);
        viewModel?.Lookup?.CloseCard();
        UpdateRevealButton();
    }

    private void OnWordBoxesChanged(object? sender, EventArgs e)
    {
        UpdateCursorTargets();
        UpdateHover();
        UpdateRevealButton();
        if (displayedCard is not null)
            PositionCard(displayedCard);
    }

    private void OnSubtitlesShifted(object? sender, EventArgs e)
    {
        UpdateCursorTargets();
        UpdateHover();
        UpdateRevealButton();
        if (displayedCard is not null)
            PositionCard(displayedCard);
    }

    private void OnTranslationsChanged(object? sender, EventArgs e) =>
        viewModel?.Lookup?.OnTranslationsChanged();

    private bool BlursTranslations => settingsStore?.Current.Subtitle.OriginalModeTranslation == OriginalModeTranslation.Blur;

    /// <summary>
    /// Reveals the blurred translation line under the pointer or gamepad cursor (a point in <see cref="PlayerRoot"/>
    /// coordinates, null when neither points anywhere); leaving it blurs it again after 300 ms.
    /// </summary>
    private void UpdateTranslationPointing(Point? inPlayerRoot)
    {
        int? cue = null;
        if (inPlayerRoot is { } point)
        {
            try
            {
                var inRoot = PlayerRoot.TransformToVisual(SubtitlesView.WordRoot).TransformPoint(point);
                foreach (var (cueIndex, area) in SubtitlesView.TranslationAreas)
                {
                    if (area.Contains(inRoot))
                    {
                        cue = cueIndex;
                        break;
                    }
                }
            }
            catch (ArgumentException)
            {
            }
        }

        if (cue is not null)
        {
            translationLeaveTimer?.Stop();
            pointedTranslationCue = cue;
            SubtitlesView.SetPointedTranslation(cue);
            return;
        }
        if (pointedTranslationCue is null || translationLeaveTimer?.IsRunning == true)
            return;
        if (translationLeaveTimer is null)
        {
            translationLeaveTimer = DispatcherQueue.CreateTimer();
            translationLeaveTimer.Interval = TimeSpan.FromMilliseconds(300);
            translationLeaveTimer.IsRepeating = false;
            translationLeaveTimer.Tick += (_, _) =>
            {
                pointedTranslationCue = null;
                SubtitlesView.SetPointedTranslation(null);
            };
        }
        translationLeaveTimer.Start();
    }

    private void UpdateRevealButton()
    {
        if (!pointerInRoot || BlursTranslations ||
            viewModel?.Subtitles is not { Mode: SubtitleDisplayMode.Original, IsOriginalAssStyle: false } ||
            SubtitlesView.PrimaryOriginalBounds() is not { } origBounds)
        {
            RevealLineButton.Visibility = Visibility.Collapsed;
            return;
        }

        Rect stageRect;
        Point pointerInStage;
        try
        {
            stageRect = SubtitlesView.WordRoot.TransformToVisual(VideoStage).TransformBounds(origBounds);
            pointerInStage = PlayerRoot.TransformToVisual(VideoStage).TransformPoint(lastPointerInRoot);
        }
        catch (ArgumentException)
        {
            RevealLineButton.Visibility = Visibility.Collapsed;
            return;
        }

        var inside = pointerInStage.X >= stageRect.Left - 48 &&
                     pointerInStage.X <= stageRect.Right + 48 &&
                     pointerInStage.Y >= stageRect.Top &&
                     pointerInStage.Y <= stageRect.Bottom;
        if (!inside)
        {
            RevealLineButton.Visibility = Visibility.Collapsed;
            return;
        }

        var btnHeight = RevealLineButton.ActualHeight > 0 ? RevealLineButton.ActualHeight : 24;
        Canvas.SetLeft(RevealLineButton, stageRect.Right + 8);
        Canvas.SetTop(RevealLineButton, stageRect.Top + (stageRect.Height - btnHeight) / 2.0);
        RevealLineButton.Visibility = Visibility.Visible;
    }

    private void OnRevealLineClick(object sender, RoutedEventArgs e) =>
        viewModel?.Handle(new(InputAction.ShowLineTranslation));

    private void UpdateHover()
    {
        UpdateRevealButton();
        if (gamepadCursor?.IsVisible != true)
            UpdateTranslationPointing(pointerInRoot ? lastPointerInRoot : null);
        if (gamepadCursor?.IsVisible == true || viewModel?.Lookup is not { IsAvailable: true } lookup)
            return;
        if (!pointerInRoot)
        {
            lookup.PointerAt(null);
            return;
        }
        try
        {
            var inRoot = PlayerRoot.TransformToVisual(SubtitlesView.WordRoot).TransformPoint(lastPointerInRoot);
            lookup.PointerAt(SubtitlesView.HitTest(inRoot));
        }
        catch (ArgumentException)
        {
            lookup.PointerAt(null);
        }
    }

    private void OnLookupMarksChanged(object? sender, EventArgs e) => SubtitlesView.RefreshMarks();

    private void OnLookupPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayerLookup.HoveredSpan))
        {
            UpdateLookupHighlight();
            return;
        }
        if (e.PropertyName != nameof(PlayerLookup.Card) || viewModel?.Lookup is not { } lookup)
            return;

        var card = lookup.Card;
        displayedCard = card;
        shiftLock.SetCardOpen(card is not null);
        UpdateLookupHighlight();
        if (card is null)
        {
            cardOpenStamp = 0;
            CardView.Hide();
            return;
        }

        cardOpenStamp = lookup.CardOpeningTimestamp;
        CardView.Show(card);
        PositionCard(card);
    }

    private void OnCardViewSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (displayedCard is not null)
            PositionCard(displayedCard);
    }

    private void OnCardViewLayoutUpdated(object? sender, object e)
    {
        if (CardView.FadePending && CardView.ActualHeight > 0 && displayedCard is not null)
        {
            PositionCard(displayedCard);
            CardView.FadeIn();
        }
        if (cardOpenStamp == 0 || CardView.Visibility != Visibility.Visible)
            return;
        var ms = (long)Stopwatch.GetElapsedTime(cardOpenStamp).TotalMilliseconds;
        cardOpenStamp = 0;
        if (cardLogCount < 20 && appLog is not null)
        {
            cardLogCount++;
            appLog.Write("lookup.card", FormattableString.Invariant($"ms={ms}"));
        }
    }

    private void PositionCard(LookupCard card)
    {
        if (SubtitlesView.BoundsOf(card.Span) is not { } unitRect)
            return;

        Rect stageRect;
        try
        {
            stageRect = SubtitlesView.WordRoot.TransformToVisual(VideoStage).TransformBounds(unitRect);
        }
        catch (ArgumentException)
        {
            return;
        }

        var cardWidth = CardView.ActualWidth > 0 ? CardView.ActualWidth : 350;
        var cardHeight = CardView.ActualHeight;
        var maxLeft = Math.Max(8, VideoStage.ActualWidth - cardWidth - 8);
        var left = Math.Clamp(stageRect.Left + (stageRect.Width - cardWidth) / 2.0, 8, maxLeft);
        var top = Math.Max(8, stageRect.Top - cardHeight - 14);
        Canvas.SetLeft(CardView, left);
        Canvas.SetTop(CardView, top);
    }

    private void OnCardPointerEntered(object? sender, EventArgs e) => viewModel?.Lookup?.PointerOverCard(true);
    private void OnCardPointerExited(object? sender, EventArgs e) => viewModel?.Lookup?.PointerOverCard(false);

    private void OnControlsEntered(object sender, PointerRoutedEventArgs e) => viewModel?.SetPointerOverControls(true);
    private void OnControlsExited(object sender, PointerRoutedEventArgs e) => viewModel?.SetPointerOverControls(false);

    private void OnProgressPressed(object sender, PointerRoutedEventArgs e) => seeking = true;
    private void OnProgressReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!seeking)
            return;
        seeking = false;
        viewModel?.SeekTo(TimeSpan.FromSeconds(Progress.Value));
    }

    private void OnModeSwitchChanged(object? sender, int index)
    {
        if (viewModel is not { } vm || vm.Subtitles is null)
            return;
        vm.SetSubtitleMode(index switch
        {
            1 => SubtitleDisplayMode.Bilingual,
            2 => SubtitleDisplayMode.Translation,
            _ => SubtitleDisplayMode.Original
        });
    }

    private void OnVolumeChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (!syncingVolume)
            viewModel?.SetVolume(e.NewValue);
    }

    private void OnFlyoutOpening(object sender, object e)
    {
        if (viewModel is not { } vm || sender is not FlyoutBase flyout)
            return;
        openFlyout = flyout;
        vm.SetMenuOpen(true);
        if (flyout == AudioMenu)
        {
            AudioMenuRows.Children.Clear();
            if (vm.AudioOutputText is { } output)
            {
                AddAudioMenuText(output);
                AddAudioMenuDivider();
            }
            foreach (var track in vm.AudioTracks)
                AddAudioMenuChoice(new DropdownItem(track.Label), track.IsSelected, () => vm.SelectAudioTrack(track.Id));
            if (vm.Subtitles is { } subs)
            {
                if (vm.AudioTracks.Count > 0)
                    AddAudioMenuDivider();
                if (subs.Status == SubtitleLoadStatus.Loading)
                {
                    var pct = (int)Math.Round((subs.LoadProgress ?? 0) * 100);
                    AddAudioMenuText($"正在读取字幕… {pct}%");
                }
                else if (subs.TrackItems.Count == 0)
                {
                    AddAudioMenuText("没有文字字幕");
                }
                else
                {
                    var englishTracks = subs.TrackItems.Where(track => !track.IsDisplayOnly).ToArray();
                    AddAudioMenuText("英文字幕轨（用来翻译和查词）");
                    if (englishTracks.Length == 0)
                        AddAudioMenuText("没有英文文字字幕");
                    foreach (var track in englishTracks)
                    {
                        if (track.IsEnabled)
                            AddAudioMenuChoice(new DropdownItem(track.Label, track.Badge, DropdownBox.MarkFor(track.BadgeKind)),
                                track.IsSelected, () => vm.SelectSubtitleTrack(track.Id));
                        else
                            AddAudioMenuText(track.Label);
                    }

                    var chineseTracks = subs.TrackItems.Where(track => track.IsDisplayOnly).ToArray();
                    if (chineseTracks.Length > 0)
                    {
                        AddAudioMenuDivider();
                        AddAudioMenuText("中文字幕轨（只显示）");
                        foreach (var track in chineseTracks)
                        {
                            if (track.IsEnabled)
                                AddAudioMenuChoice(new DropdownItem(track.Label), track.IsSelected, () => vm.SelectSubtitleTrack(track.Id));
                            else
                                AddAudioMenuText(track.Label);
                        }
                    }

                    if (subs.CanUseOriginalAssStyle)
                    {
                        AddAudioMenuDivider();
                        AddAudioMenuChoice(new DropdownItem("原样显示 ASS 样式（不能查词）"),
                            subs.IsOriginalAssStyle, vm.ToggleOriginalAssStyle);
                    }
                }
            }
        }
        else if (flyout == SpeedMenu)
        {
            SpeedMenu.Items.Clear();
            foreach (var speed in vm.Speeds)
            {
                var item = new RadioMenuFlyoutItem
                {
                    Text = $"{speed.ToString("0.0#", CultureInfo.InvariantCulture)}×", GroupName = "Speed", IsChecked = speed == vm.Speed
                };
                item.Click += (_, _) => vm.SetSpeed(speed);
                SpeedMenu.Items.Add(item);
            }
        }
    }

    private void AddAudioMenuChoice(DropdownItem item, bool selected, Action action)
    {
        var row = DropdownBox.CreateRow(item, selected);
        row.Click += (_, _) =>
        {
            AudioMenu.Hide();
            action();
        };
        AudioMenuRows.Children.Add(row);
    }

    private void AddAudioMenuText(string text) => AudioMenuRows.Children.Add(new TextBlock
    {
        Text = text, FontSize = 12, Foreground = Palette.Brush("CgSubBrush"), Margin = new Thickness(6, 5, 6, 5)
    });

    private void AddAudioMenuDivider() => AudioMenuRows.Children.Add(new Border
    {
        Height = 1, Background = Palette.Brush("CgLineBrush"), Margin = new Thickness(6, 3, 6, 3)
    });

    private void OnFlyoutClosed(object sender, object e)
    {
        if (sender is not FlyoutBase flyout || openFlyout != flyout)
            return;
        openFlyout = null;
        UpdateCursorView();
        viewModel?.SetMenuOpen(false);
        if (viewModel?.Focus.Area != PlayerFocusArea.Controls || !HostWindow.Gamepad.LastInputWasGamepad)
            PlayerRoot.Focus(FocusState.Programmatic);
    }

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var control = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down);
        if (HandleKey(e.Key, control))
            e.Handled = true;
    }

    public bool HandleKey(VirtualKey key, bool control)
    {
        HostWindow.Gamepad.MarkOtherInput();
        if (TraceOverlay.IsOpen)
        {
            if (key != VirtualKey.Escape)
                return false;
            TraceOverlay.Close();
            return true;
        }
        if (viewModel is not { } vm)
            return false;
        if (key == VirtualKey.Escape)
        {
            BackFromInput(vm);
            return true;
        }
        if (openFlyout is not null || FocusManager.GetFocusedElement(XamlRoot) is TextBox)
            return false;
        if (VirtualKeyMap.ToChord(key, control) is not { } chord || !KeyboardBindings.Default.TryGetValue(chord, out var command))
            return false;
        ApplyAction(vm.Handle(command, IsFullScreen));
        return true;
    }

    private void OnPlayClick(object sender, RoutedEventArgs e) => viewModel?.Handle(new(InputAction.TogglePlay));
    private void OnPrevCueClick(object sender, RoutedEventArgs e) => viewModel?.Handle(new(InputAction.PreviousCue));
    private void OnNextCueClick(object sender, RoutedEventArgs e) => viewModel?.Handle(new(InputAction.NextCue));
    private void OnPanelClick(object sender, RoutedEventArgs e) => viewModel?.ToggleSidePanel();
    private void OnSidePanelCueClicked(int cueIndex) => viewModel?.JumpToCue(cueIndex);
    private void OnBackClick(object sender, RoutedEventArgs e) =>
        ApplyAction(viewModel?.Back(isFullScreen: false) ?? PlayerViewAction.ExitPlayer);
    private void OnFullscreenClick(object sender, RoutedEventArgs e) => ToggleFullscreen();
    private void OnVideoDoubleTapped(object sender, DoubleTappedRoutedEventArgs e) => ToggleFullscreen();

    private void BackFromInput(PlayerViewModel vm)
    {
        if (vm.Lookup?.Card is not null || !FocusDriver.ClosePopup(XamlRoot))
            ApplyAction(vm.Back(IsFullScreen));
    }

    private void ApplyAction(PlayerViewAction action)
    {
        switch (action)
        {
            case PlayerViewAction.ToggleFullScreen:
                ToggleFullscreen();
                break;
            case PlayerViewAction.ExitFullScreen:
                if (IsFullScreen)
                    ToggleFullscreen();
                break;
            case PlayerViewAction.CloseMenu:
                openFlyout?.Hide();
                break;
            case PlayerViewAction.ExitPlayer:
                if (IsFullScreen)
                    ToggleFullscreen();
                HostWindow.Navigator.GoBack();
                break;
        }
    }

    private void ToggleFullscreen()
    {
        viewModel?.ReportActivity();
        var window = HostWindow.AppWindow;
        var full = window.Presenter.Kind != AppWindowPresenterKind.FullScreen;
        window.SetPresenter(full ? AppWindowPresenterKind.FullScreen : AppWindowPresenterKind.Overlapped);
        FullscreenIcon.Kind = full ? "fullExit" : "full";
    }

    private void ApplyDisplay(WindowDisplay display)
    {
        if (engine is not { } active || settingsStore is null)
            return;
        var kind = settingsStore.Current.Playback.DisplayKindOf(display.Id);
        appliedDisplayKind = kind;
        active.ApplyDisplay(display.Hdr, kind);
        var log = ((App)Application.Current).Services.Provider.GetRequiredService<IAppLog>();
        var state = display.Hdr;
        var peak = state.TargetPeakNits is { } nits ? FormattableString.Invariant($"{nits}") : "auto";
        var hint = MpvVideoOptions.ForDisplay(state, kind).Single(option => option.Key == "target-colorspace-hint").Value;
        log.Write("display.target", FormattableString.Invariant(
            $"id={display.Id ?? "unknown"} kind={kind} hdr={state.IsHdrEnabled} peak={peak} hint={hint} scale={VideoPanel.CompositionScaleX}"));
    }

    /// <summary>The kind of the current screen was changed in settings (UX-SET-08): apply it without reopening.</summary>
    private void OnDisplaySettingsChanged(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(() =>
    {
        if (displayMonitor?.Current is { } display && settingsStore is not null &&
            settingsStore.Current.Playback.DisplayKindOf(display.Id) != appliedDisplayKind)
            OnDisplayChanged(display);
    });

    private async void OnDisplayChanged(WindowDisplay display)
    {
        ApplyDisplay(display);
        var active = engine;
        if (active is null)
            return;
        await Task.Delay(1000);
        if (engine != active)
            return;
        var log = ((App)Application.Current).Services.Provider.GetRequiredService<IAppLog>();
        LogTarget(log, active, "display");
    }

    private static Action<string, string>? CreateMpvLog(IServiceProvider services)
    {
        if (Environment.GetEnvironmentVariable("CINEGLOSS_MPV_LOG") != "1")
            return null;

        var directory = services.GetRequiredService<AppDataPaths>().LogsDirectory;
        var path = Path.Combine(directory, $"mpv-{DateTime.Now:yyyyMMdd-HHmmss}.log");
        return (prefix, message) =>
        {
            try { File.AppendAllText(path, $"[{prefix}] {message}"); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        };
    }

    private static void LogStartup(IAppLog log, MpvPlaybackEngine active, long elapsedMs)
    {
        // Property notifications can arrive after PLAYBACK_RESTART. Query the active video directly.
        var codec = active.GetPropertyString("current-tracks/video/codec") ?? "unknown";
        var width = active.GetPropertyString("video-params/w") ?? "0";
        var height = active.GetPropertyString("video-params/h") ?? "0";
        var hwdec = active.GetPropertyString("hwdec-current") ?? "unknown";
        log.Write("playback.started", FormattableString.Invariant($"ms={elapsedMs} codec={codec} width={width} height={height} hwdec={hwdec}"));
        LogTarget(log, active, "start");
    }

    private static void LogTarget(IAppLog log, MpvPlaybackEngine active, string reason)
    {
        var (transfer, primaries, peak) = ReadTarget(active.GetPropertyString("video-target-params"));
        var position = active.GetPropertyString("time-pos") ?? "unknown";
        log.Write("video.target", $"reason={reason} trc={transfer} prim={primaries} peak={peak} pos={position}");
    }

    private static (string Transfer, string Primaries, string Peak) ReadTarget(string? value)
    {
        if (value is null)
            return ("unknown", "unknown", "unknown");
        try
        {
            using var json = JsonDocument.Parse(value);
            if (json.RootElement.ValueKind == JsonValueKind.Object)
            {
                var transfer = json.RootElement.TryGetProperty("gamma", out var gamma) && gamma.ValueKind == JsonValueKind.String
                    ? gamma.GetString() : null;
                var primaries = json.RootElement.TryGetProperty("primaries", out var primary) && primary.ValueKind == JsonValueKind.String
                    ? primary.GetString() : null;
                var peak = json.RootElement.TryGetProperty("max-luma", out var luma) && luma.ValueKind == JsonValueKind.Number
                    ? luma.GetRawText() : "unknown";
                return (transfer ?? "unknown", primaries ?? "unknown", peak);
            }
        }
        catch (JsonException) { }
        return ("unknown", "unknown", "unknown");
    }

    protected override async void OnNavigatedFrom(NavigationEventArgs e) => await CloseAsync();

    internal Task CloseAsync() => closing ??= CloseCoreAsync();

    private async Task CloseCoreAsync()
    {
        if (serverNotices is not null)
            serverNotices.PropertyChanged -= OnServerNoticeChanged;
        serverNotices = null;
        if (serverReporter is not null)
            serverReporter.Notice -= serverNoticeHandler;
        serverReporter = null;
        serverNoticeHandler = null;
        session = null;
        audioRetry?.Cancel();
        controlsAnimation?.Stop();
        DetachGamepadCursor();
        closingForExit = true;
        TraceOverlay.Closed -= OnTraceOverlayClosed;
        if (TraceOverlay.IsOpen)
            TraceOverlay.Close();
        pausedByTraceOverlay = false;
        traceReturnFocus = null;
        if (viewModel is { } vm)
        {
            viewModel = null;
            reconnectDialog?.Hide();
            vm.Focus.PropertyChanged -= OnPlayerFocusChanged;
            vm.PropertyChanged -= OnViewModelChanged;
            if (vm.Subtitles is { } subs)
                subs.PropertyChanged -= OnViewModelChanged;
            if (vm.Lookup is { } lookup)
            {
                lookup.PropertyChanged -= OnLookupPropertyChanged;
                lookup.MarksChanged -= OnLookupMarksChanged;
            }
            await vm.DisposeAsync();
        }
        displayedCard = null;
        CardView.Hide();
        RevealLineButton.Visibility = Visibility.Collapsed;
        if (translationPanel is { } panel)
        {
            translationPanel = null;
            panel.PropertyChanged -= OnTranslationPanelChanged;
            SidePanel.TranslationPanel.GoToSettingsRequested -= OnGoToSettingsRequested;
            SidePanel.TranslationPanel.RetranslateRequested -= OnRetranslateRequested;
            SidePanel.TranslationPanel.ToastRequested -= OnPanelToastRequested;
            SidePanel.TranslationPanel.TraceRequested -= OnTraceRequested;
            SidePanel.TranslationPanel.BindSubtitles(null);
            SidePanel.TranslationPanel.Bind(null);
            panel.Dispose();
        }
        if (modelChoice is { } choice)
        {
            modelChoice = null;
            choice.PropertyChanged -= OnModelChoiceChanged;
            SidePanel.TranslationPanel.BindModelChoice(null);
            choice.Dispose();
        }
        if (playerTranslations is { } translations)
        {
            playerTranslations = null;
            translations.Changed -= OnTranslationsChanged;
            translations.Dispose();
        }
        if (playerReference is { } reference)
        {
            playerReference = null;
            SidePanel.TranslationPanel.BindReference(null);
            reference.Dispose();
        }
        var active = engine;
        engine = null;
        audioObservation?.Dispose();
        audioObservation = null;
        startupObservation?.Dispose();
        startupObservation = null;
        displayMonitor?.Dispose();
        displayMonitor = null;
        appliedDisplayKind = null;
        binder?.Detach();
        binder = null;
        subtitleLift?.Detach();
        subtitleLift = null;
        translationLeaveTimer?.Stop();
        if (settingsStore is not null)
        {
            settingsStore.Changed -= OnSubtitleSettingsChanged;
            settingsStore.Changed -= OnDisplaySettingsChanged;
        }
        if (cueStripRendering)
        {
            cueStripRendering = false;
            CompositionTarget.Rendering -= OnCueStripRendering;
        }
        if (active is not null)
            await active.DisposeAsync();
    }

    private sealed class AudioObserver(Action<AudioOutputInfo> onChanged) : IObserver<PlaybackState>
    {
        private AudioOutputInfo? previous;

        public void OnNext(PlaybackState state)
        {
            var output = state.AudioOutput;
            if (output == previous)
                return;
            previous = output;
            if (output is not null)
                onChanged(output);
        }

        public void OnError(Exception error) { }
        public void OnCompleted() { }
    }

    private sealed class StartupObserver(Action<long> onStarted) : IObserver<PlaybackState>
    {
        private long start;
        private bool reported;

        public void Begin() => Volatile.Write(ref start, Stopwatch.GetTimestamp());
        public void OnNext(PlaybackState state)
        {
            if (reported || !state.HasStarted)
                return;
            reported = true;
            onStarted((long)Stopwatch.GetElapsedTime(Volatile.Read(ref start)).TotalMilliseconds);
        }
        public void OnError(Exception error) { }
        public void OnCompleted() { }
    }
}
