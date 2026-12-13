using CineGloss.Core.Translation.Queue;
using System.ComponentModel;
using CineGloss.App.Windows.Controls;
using CineGloss.App.Windows.Input;
using CineGloss.App.Windows.Themes;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Input;
using CineGloss.Core.Library;
using CineGloss.App.Windows.Files;
using CineGloss.Presentation.Navigation;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Player.Translation;
using CineGloss.Presentation.Settings;
using CineGloss.Presentation.Shell;
using Microsoft.Extensions.DependencyInjection;
using DispatcherQueuePriority = Microsoft.UI.Dispatching.DispatcherQueuePriority;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.System;
using CoreKeyStates = Windows.UI.Core.CoreVirtualKeyStates;

namespace CineGloss.App.Windows.Pages;

public sealed partial class ShellPage : Page, IGamepadHandler, IKeyHandler
{
    private static App Host => (App)Application.Current;
    private readonly TranslationTasksViewModel tasks;
    private readonly ScanIndicatorViewModel scan;
    private readonly ServerNoticeViewModel serverNotices;
    private KeyedRows<TranslationJobKey, QueueRowItem, TaskRowView>? taskRows;
    private readonly UpdateViewModel updates;
    private static readonly PageKey[] Sections = [PageKey.Home, PageKey.Movies, PageKey.Tv, PageKey.Recent, PageKey.Settings];
    /// <summary>Scroll distance after which the top bar turns to glass (UX-NAV-01).</summary>
    private const double GlassAfter = 40;
    /// <summary>Below this window width the tabs and the search pill fold away (UX-NAV-03).</summary>
    private const double NarrowWidth = 900;
    private readonly SlidingIndicator navIndicator;
    private IBackdropPage? backdropPage;
    private Storyboard? glassFade;
    private Storyboard? dotPulse;
    private Storyboard? scanFade;
    private bool glassOn;
    private PageRequest? current;
    private bool picking;
    private bool confirmingRestart;

    public ShellPage()
    {
        InitializeComponent();
        tasks = Host.Services.Provider.GetRequiredService<TranslationTasksViewModel>();
        tasks.PropertyChanged += OnTasksChanged;
        RenderTasks();
        scan = Host.Services.Provider.GetRequiredService<ScanIndicatorViewModel>();
        scan.PropertyChanged += OnScanChanged;
        RenderScan();
        serverNotices = Host.Services.Provider.GetRequiredService<ServerNoticeViewModel>();
        serverNotices.PropertyChanged += OnServerNoticeChanged;
        OnServerNoticeChanged(null, new(nameof(ServerNoticeViewModel.ExpiredText)));
        updates = Host.Services.Provider.GetRequiredService<UpdateViewModel>();
        updates.PropertyChanged += OnUpdatesChanged;
        RenderUpdateBanner();
        navIndicator = new SlidingIndicator(NavPill, NavLayer);
        ContentFrame.Navigated += OnContentNavigated;
        ShellRoot.SizeChanged += (_, e) => ApplyWidth(e.NewSize.Width);
        SettingsButton.PointerEntered += (_, _) => SettingsIcon.PlayEnter();
        SettingsButton.GotFocus += (_, _) => SettingsIcon.PlayEnter();
        SettingsButton.PointerExited += (_, _) => SettingsIcon.PlayLeave();
        SettingsButton.LostFocus += (_, _) => SettingsIcon.PlayLeave();
        SetGlass(true, animate: false);
        FocusDriver.Track(TasksFlyout);
        FocusDriver.Track(ScanFlyout);
        FocusDriver.Track(SearchFlyoutHost);
        SearchPanel.TitleSelected += OnSearchTitleSelected;
        SearchPanel.CloseRequested += (_, _) => SearchFlyoutHost.Hide();
        ShellRoot.AddHandler(PointerPressedEvent, new PointerEventHandler(OnOtherPointerInput), true);
        ShellRoot.AddHandler(PointerMovedEvent, new PointerEventHandler(OnOtherPointerInput), true);
    }

    internal UIElement TitleBarElement => ShellTitleBar;

    private void ApplyWidth(double width)
    {
        var wide = width >= NarrowWidth ? Visibility.Visible : Visibility.Collapsed;
        NavHost.Visibility = wide;
        SearchButton.Visibility = wide;
    }

    /// <summary>Pages with a backdrop (home, detail) keep the bar clear until they scroll; others get glass at once.</summary>
    private void OnContentNavigated(object sender, Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        if (backdropPage is not null)
            backdropPage.ScrollOffsetChanged -= OnPageScrolled;
        backdropPage = ContentFrame.Content as IBackdropPage;
        if (backdropPage is not null)
            backdropPage.ScrollOffsetChanged += OnPageScrolled;
        SetGlass(backdropPage is null || backdropPage.ScrollOffset > GlassAfter, animate: false);
    }

    private void OnPageScrolled(object? sender, double offset) => SetGlass(offset > GlassAfter, animate: true);

    private void SetGlass(bool on, bool animate)
    {
        if (on == glassOn && glassFade is null && TopGlass.Opacity == (on ? 1 : 0))
            return;
        glassOn = on;
        glassFade?.Stop();
        glassFade = null;
        if (!animate || Motion.IsReduced)
        {
            TopGlass.Opacity = on ? 1 : 0;
            TopShade.Opacity = on ? 0 : 1;
            return;
        }
        var board = new Storyboard();
        board.Children.Add(Fade(TopGlass, on ? 1 : 0));
        board.Children.Add(Fade(TopShade, on ? 0 : 1));
        board.Completed += (_, _) =>
        {
            if (ReferenceEquals(glassFade, board))
                glassFade = null;
        };
        glassFade = board;
        board.Begin();
    }

    private static DoubleAnimation Fade(UIElement element, double to)
    {
        var animation = new DoubleAnimation { To = to, Duration = Motion.Standard };
        Storyboard.SetTarget(animation, element);
        Storyboard.SetTargetProperty(animation, "Opacity");
        return animation;
    }

    private void OnTasksChanged(object? sender, PropertyChangedEventArgs e) => RenderTasks();

    private void OnScanChanged(object? sender, PropertyChangedEventArgs e) => RenderScan();
    private void OnServerNoticeChanged(object? sender, PropertyChangedEventArgs e)
    {
        ServerBanner.Message = serverNotices.ExpiredText ?? "";
        ServerBanner.IsOpen = serverNotices.ExpiredText is not null;
    }

    private void OnServerRelogin(object sender, RoutedEventArgs e) => Host.OpenLibrarySettings();

    private void OnScanPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (scan.IsVisible && !ScanFlyout.IsOpen && e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Mouse)
            ScanFlyout.ShowAt(ScanButton, new FlyoutShowOptions { ShowMode = FlyoutShowMode.TransientWithDismissOnPointerMoveAway });
    }

    private void RenderScan()
    {
        if (scan.IsVisible)
        {
            scanFade?.Stop();
            scanFade = null;
            ScanButton.Visibility = Visibility.Visible;
            ScanButton.Opacity = 1;
            ScanBadgeText.Text = scan.Text;
            AutomationProperties.SetName(ScanButton, scan.Text);
            ScanRing.IsActive = scan.IsScanning;
            ScanRing.Visibility = scan.IsScanning ? Visibility.Visible : Visibility.Collapsed;
            ScanCheck.Visibility = scan.IsScanning ? Visibility.Collapsed : Visibility.Visible;
            ScanListHost.Children.Clear();
            foreach (var source in scan.Sources)
            {
                var row = new StackPanel { Spacing = 3 };
                row.Children.Add(new TextBlock { Text = source.Label, FontSize = 13, TextWrapping = TextWrapping.Wrap });
                row.Children.Add(new TextBlock { Text = source.Status, FontSize = 12, Foreground = Palette.Brush("CgSubBrush") });
                var grid = new Grid { ColumnSpacing = 9 };
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                grid.Children.Add(source.Icon == "folder" ? new IconView { Kind = "folder", Size = 16 }
                    : new FontIcon { Glyph = "\uE8F1", FontSize = 16 });
                Grid.SetColumn(row, 1);
                grid.Children.Add(row);
                ScanListHost.Children.Add(grid);
            }
        }
        else if (ScanButton.Visibility == Visibility.Visible && scanFade is null)
        {
            ScanFlyout.Hide();
            if (Motion.IsReduced)
            {
                ScanButton.Visibility = Visibility.Collapsed;
                return;
            }
            var storyboard = new Storyboard();
            storyboard.Children.Add(Fade(ScanButton, 0));
            storyboard.Completed += (_, _) =>
            {
                if (ReferenceEquals(scanFade, storyboard))
                {
                    ScanButton.Visibility = Visibility.Collapsed;
                    scanFade = null;
                }
            };
            scanFade = storyboard;
            storyboard.Begin();
        }
    }

    private void OnUpdatesChanged(object? sender, PropertyChangedEventArgs e) => RenderUpdateBanner();

    private void RenderUpdateBanner()
    {
        UpdateBanner.IsOpen = updates.IsBannerVisible;
        UpdateBanner.Severity = updates.Stage == UpdateStage.DownloadFailed
            ? InfoBarSeverity.Warning
            : InfoBarSeverity.Informational;
        UpdateBanner.Message = updates.BannerText;
        var actionText = updates.BannerActionText;
        if (string.IsNullOrEmpty(actionText))
        {
            UpdateBannerAction.Visibility = Visibility.Collapsed;
        }
        else
        {
            UpdateBannerAction.Content = actionText;
            UpdateBannerAction.Visibility = Visibility.Visible;
        }
    }

    private void OnUpdateBannerClosed(InfoBar sender, object args) => updates.DismissBanner();

    private async void OnUpdateBannerActionClick(object sender, RoutedEventArgs e)
    {
        if (updates.CanDownload)
        {
            await updates.DownloadAsync(CancellationToken.None);
            return;
        }
        if (updates.CanRestart)
            await ConfirmAndRestartAsync();
    }

    internal async Task ConfirmAndRestartAsync()
    {
        if (confirmingRestart || !updates.CanRestart)
            return;
        if (updates.RestartConfirmation is { } message)
        {
            confirmingRestart = true;
            try
            {
                var dialog = new ContentDialog
                {
                    XamlRoot = XamlRoot,
                    RequestedTheme = ActualTheme,
                    Title = "立即重启？",
                    Content = message,
                    PrimaryButtonText = "立即重启",
                    CloseButtonText = "取消",
                    DefaultButton = ContentDialogButton.Close
                };
                if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                    return;
            }
            finally
            {
                confirmingRestart = false;
            }
        }
        updates.Restart();
    }

    private void RenderTasks()
    {
        TasksButton.Visibility = tasks.IsVisible ? Visibility.Visible : Visibility.Collapsed;
        TasksBadgeText.Text = tasks.BadgeText;
        PulseDot(tasks.IsVisible && tasks.IsRunning);
        taskRows ??= new KeyedRows<TranslationJobKey, QueueRowItem, TaskRowView>(
            TasksListHost, item => item.Key, CreateTaskRow, UpdateTaskRow, row => row.Root);
        taskRows.Show(tasks.Items);
        for (var i = 0; i < TasksListHost.Children.Count; i++)
        {
            if (TasksListHost.Children[i] is Border row)
                row.BorderThickness = new Thickness(0, i == 0 ? 0 : 1, 0, 0);
        }
    }

    /// <summary>The blue dot blinks while a task is translating (UX-BRW-08); it stays lit with reduced motion.</summary>
    private void PulseDot(bool on)
    {
        on &= !Motion.IsReduced;
        if (on == dotPulse is not null)
            return;
        dotPulse?.Stop();
        dotPulse = null;
        TasksDot.Opacity = 1;
        if (!on)
            return;
        var animation = new DoubleAnimation
        {
            From = 1,
            To = 0.35,
            Duration = TimeSpan.FromMilliseconds(600),
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        Storyboard.SetTarget(animation, TasksDot);
        Storyboard.SetTargetProperty(animation, "Opacity");
        dotPulse = new Storyboard();
        dotPulse.Children.Add(animation);
        dotPulse.Begin();
    }

    private TaskRowView CreateTaskRow(QueueRowItem item)
    {
        var grid = new Grid { RowSpacing = 8, ColumnSpacing = 10 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var title = new TextBlock { FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        var trackLabel = new TextBlock
        {
            FontSize = 11, Foreground = Palette.Brush("CgFaintBrush"), MaxWidth = 132,
            VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
        };
        Grid.SetColumn(trackLabel, 1);
        var status = new TextBlock { FontSize = 13, Foreground = Palette.Brush("CgSubBrush") };
        Grid.SetColumn(status, 2);
        // 4px bar that only grows (UX-BRW-08): the filled column's star width is the progress.
        var bar = new Grid { Height = 4, CornerRadius = new CornerRadius(2), Background = Palette.Brush("CgFill2Brush") };
        var done = new ColumnDefinition { Width = new GridLength(0, GridUnitType.Star) };
        var rest = new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) };
        bar.ColumnDefinitions.Add(done);
        bar.ColumnDefinitions.Add(rest);
        bar.Children.Add(new Border { Background = Palette.Brush("CgAccentBrush"), CornerRadius = new CornerRadius(2) });
        Grid.SetRow(bar, 1);
        Grid.SetColumnSpan(bar, 3);
        grid.Children.Add(title);
        grid.Children.Add(trackLabel);
        grid.Children.Add(status);
        grid.Children.Add(bar);

        var button = new Button
        {
            Style = (Style)Application.Current.Resources["CgGhostButtonStyle"],
            Height = double.NaN,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(8, 10, 8, 10),
            Margin = new Thickness(-8, 0, -8, 0),
            Content = grid
        };
        var mediaId = item.MediaId;
        button.Click += async (_, _) =>
        {
            TasksFlyout.Hide();
            var media = Host.Services.Provider.GetRequiredService<IMediaItemRepository>().Find(mediaId);
            if (media is not null)
                await Host.OpenPathAsync(media.Path, XamlRoot, openTranslationPanel: true);
        };
        var root = new Border { BorderBrush = Palette.Brush("CgLineBrush"), Child = button };
        return new TaskRowView(root, title, trackLabel, status, done, rest);
    }

    private static void UpdateTaskRow(TaskRowView row, QueueRowItem item)
    {
        row.Title.Text = item.Title;
        row.TrackLabel.Text = item.TrackLabel;
        row.Status.Text = item.StatusText;
        row.Shown = Math.Max(row.Shown, Math.Clamp(item.Progress, 0, 1));
        row.Done.Width = new GridLength(row.Shown, GridUnitType.Star);
        row.Rest.Width = new GridLength(1 - row.Shown, GridUnitType.Star);
    }

    private sealed class TaskRowView(Border root, TextBlock title, TextBlock trackLabel, TextBlock status, ColumnDefinition done, ColumnDefinition rest)
    {
        public Border Root { get; } = root;
        public TextBlock Title { get; } = title;
        public TextBlock TrackLabel { get; } = trackLabel;
        public TextBlock Status { get; } = status;
        public ColumnDefinition Done { get; } = done;
        public ColumnDefinition Rest { get; } = rest;
        public double Shown { get; set; }
    }

    internal void ShowContent(PageRequest request)
    {
        if (current != request)
        {
            switch (request.Page)
            {
                case PageKey.Home:
                    Motion.Navigate(ContentFrame, typeof(HomePage));
                    break;
                case PageKey.Recent:
                    Motion.Navigate(ContentFrame, typeof(RecentPage));
                    break;
                case PageKey.Movies:
                    Motion.Navigate(ContentFrame, typeof(LibraryWallPage), MediaKind.Movie);
                    break;
                case PageKey.Tv:
                    Motion.Navigate(ContentFrame, typeof(LibraryWallPage), MediaKind.Tv);
                    break;
                case PageKey.Detail:
                    Motion.Navigate(ContentFrame, typeof(TitleDetailPage), request.TitleId ?? 0L);
                    break;
                case PageKey.Settings:
                    Motion.Navigate(ContentFrame, typeof(SettingsPage), request.OpenLibrarySettings);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(request));
            }
            current = request;
        }
        if (ContentFrame.Content is RecentPage recent)
            recent.Refresh();
        else if (ContentFrame.Content is HomePage home)
            home.Refresh();
        UpdateSelectedButtons();
    }

    /// <summary>The sliding pill follows the current tab; on pages outside the tabs it fades out (UX-VIS-20).</summary>
    private void UpdateSelectedButtons()
    {
        var page = current?.Page;
        Button? tab = page switch
        {
            PageKey.Home => HomeButton,
            PageKey.Movies => MoviesButton,
            PageKey.Tv => TvButton,
            PageKey.Recent => RecentButton,
            _ => null
        };
        foreach (var button in new[] { HomeButton, MoviesButton, TvButton, RecentButton })
        {
            if (ReferenceEquals(button, tab))
                button.Foreground = Palette.Brush("CgTextBrush");
            else
                button.ClearValue(ForegroundProperty);
        }
        navIndicator.MoveTo(tab);
        SettingsButton.Background = Palette.Brush(page == PageKey.Settings ? "CgFill3Brush" : "CgFill1Brush");
    }

    private void OnHome(object sender, RoutedEventArgs e) => Host.MainWindow.Navigator.Navigate(new PageRequest(PageKey.Home), true);
    private void OnRecent(object sender, RoutedEventArgs e) => Host.MainWindow.Navigator.Navigate(new PageRequest(PageKey.Recent), true);
    private void OnMovies(object sender, RoutedEventArgs e) => Host.MainWindow.Navigator.Navigate(new PageRequest(PageKey.Movies), true);
    private void OnTv(object sender, RoutedEventArgs e) => Host.MainWindow.Navigator.Navigate(new PageRequest(PageKey.Tv), true);
    private void OnSettings(object sender, RoutedEventArgs e) => Host.MainWindow.Navigator.Navigate(new PageRequest(PageKey.Settings), true);

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var control = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreKeyStates.Down);
        if (HandleKey(e.Key, control))
            e.Handled = true;
    }

    public bool HandleKey(VirtualKey key, bool control)
    {
        Host.MainWindow.Gamepad.MarkOtherInput();
        if (!control && MoveFromButton(key))
            return true;
        if (VirtualKeyMap.ToChord(key, control) is not { } chord ||
            !KeyboardBindings.Default.TryGetValue(chord, out var command) ||
            command.Action is not (InputAction.OpenFile or InputAction.Back or InputAction.Search))
            return false;
        RunKeyCommand(command.Action);
        return true;
    }

    private async void RunKeyCommand(InputAction action)
    {
        if (action == InputAction.OpenFile)
            await OpenFileAsync();
        else if (action == InputAction.Search)
            OpenSearch();
        else if (action == InputAction.Back)
        {
            if (!FocusDriver.ClosePopup(XamlRoot))
                Host.MainWindow.Navigator.GoBack();
        }
    }

    /// <summary>
    /// Arrow keys on a button move focus to the nearest element in that direction (UX-NAV-09). The pages'
    /// ScrollViewers would otherwise take the key and scroll; they still do when nothing lies that way.
    /// Text boxes, lists and sliders keep their own arrow keys.
    /// </summary>
    private bool MoveFromButton(VirtualKey key)
    {
        var direction = key switch
        {
            VirtualKey.Left => InputDirection.Left,
            VirtualKey.Up => InputDirection.Up,
            VirtualKey.Right => InputDirection.Right,
            VirtualKey.Down => InputDirection.Down,
            _ => (InputDirection?)null
        };
        if (direction is not { } move || FocusManager.GetFocusedElement(XamlRoot) is not Microsoft.UI.Xaml.Controls.Primitives.ButtonBase)
            return false;
        return FocusDriver.Move(XamlRoot, move, ShellRoot, FocusContent);
    }

    private static void OnOtherPointerInput(object sender, PointerRoutedEventArgs e) =>
        Host.MainWindow.Gamepad.MarkOtherInput();

    void IGamepadHandler.OnGamepad(GamepadEvent e)
    {
        if (GamepadBindings.Resolve(InputContext.Browse, e) is not { } command)
            return;

        switch (command.Action)
        {
            case InputAction.Navigate:
                if (!FocusDriver.Move(XamlRoot, command.Direction, ShellRoot, FocusContent))
                    FocusDriver.ScrollFocusedPage(XamlRoot, command.Direction);
                break;
            case InputAction.Confirm:
                if (!FocusDriver.EnsureFocusIn(XamlRoot, ShellRoot, FocusContent))
                    FocusDriver.Confirm(XamlRoot);
                break;
            case InputAction.Back:
                if (!FocusDriver.ClosePopup(XamlRoot))
                    Host.MainWindow.Navigator.GoBack();
                break;
            case InputAction.SwitchSection:
                if (ContentFrame.Content is IGamepadSwitchTarget switchTarget && switchTarget.TrySwitch(command.Amount))
                    break;
                var next = Array.IndexOf(Sections, current?.Page ?? PageKey.Home) + command.Amount;
                if (next >= 0 && next < Sections.Length)
                    NavigateFromGamepad(Sections[next]);
                break;
            case InputAction.OpenSettings:
                NavigateFromGamepad(PageKey.Settings);
                break;
            case InputAction.More:
                FocusDriver.More(XamlRoot);
                break;
            case InputAction.Search:
                OpenSearch();
                break;
        }
    }

    private void OnSearchClick(object sender, RoutedEventArgs e) => OpenSearch();

    private void OpenSearch()
    {
        SearchPanel.Width = Math.Max(240, Math.Min(620, ShellRoot.ActualWidth - 52));
        SearchFlyoutHost.ShowAt(SearchAnchor);
    }

    private void OnSearchFlyoutOpened(object sender, object e) => SearchPanel.PrepareAndFocus();

    private void OnSearchTitleSelected(object? sender, long titleId)
    {
        SearchFlyoutHost.Hide();
        Host.MainWindow.Navigator.Navigate(new PageRequest(PageKey.Detail, titleId), false);
    }

    void IGamepadHandler.OnGamepadFrame(double rightX, double rightY, TimeSpan elapsed) { }

    void IGamepadHandler.ReleaseGamepad() { }

    private void NavigateFromGamepad(PageKey page)
    {
        var request = new PageRequest(page);
        Host.MainWindow.Navigator.Navigate(request, true);
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            if (IsLoaded && current == request && Host.MainWindow.Gamepad.LastInputWasGamepad)
                FocusContent();
        });
    }

    private void FocusContent()
    {
        var first = FocusManager.FindFirstFocusableElement(ContentFrame) as Control;
        var navigation = current?.Page switch
        {
            PageKey.Recent => RecentButton,
            PageKey.Movies => MoviesButton,
            PageKey.Tv => TvButton,
            PageKey.Settings => SettingsButton,
            _ => HomeButton
        };
        if (first?.Focus(FocusState.Keyboard) != true)
            navigation.Focus(FocusState.Keyboard);
    }

    internal async Task OpenFileAsync()
    {
        if (picking)
            return;
        picking = true;
        try
        {
            var picker = Host.Services.Provider.GetRequiredService<VideoFilePicker>();
            if (await picker.PickAsync(Host.MainWindow.AppWindow.Id) is { } path)
                await Host.OpenPathAsync(path, XamlRoot);
        }
        finally { picking = false; }
    }
}
