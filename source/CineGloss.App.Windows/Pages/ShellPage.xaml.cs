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
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using CoreKeyStates = Windows.UI.Core.CoreVirtualKeyStates;

namespace CineGloss.App.Windows.Pages;

public sealed partial class ShellPage : Page, IGamepadHandler
{
    private static App Host => (App)Application.Current;
    private readonly TranslationTasksViewModel tasks;
    private KeyedRows<QueueRowItem, TaskRowView>? taskRows;
    private readonly UpdateViewModel updates;
    private static readonly PageKey[] Sections = [PageKey.Home, PageKey.Recent, PageKey.Movies, PageKey.Tv, PageKey.Settings];
    private PageRequest? current;
    private bool collapsed;
    private bool picking;
    private bool confirmingRestart;

    public ShellPage()
    {
        InitializeComponent();
        tasks = Host.Services.Provider.GetRequiredService<TranslationTasksViewModel>();
        tasks.PropertyChanged += OnTasksChanged;
        RenderTasks();
        updates = Host.Services.Provider.GetRequiredService<UpdateViewModel>();
        updates.PropertyChanged += OnUpdatesChanged;
        RenderUpdateBanner();
        ActualThemeChanged += OnActualThemeChanged;
        FocusDriver.Track(TasksFlyout);
        FocusDriver.Track(SearchFlyoutHost);
        SearchPanel.TitleSelected += OnSearchTitleSelected;
        SearchPanel.CloseRequested += (_, _) => SearchFlyoutHost.Hide();
        ShellRoot.AddHandler(PointerPressedEvent, new PointerEventHandler(OnOtherPointerInput), true);
        ShellRoot.AddHandler(PointerMovedEvent, new PointerEventHandler(OnOtherPointerInput), true);
    }

    internal UIElement TitleBarElement => ShellTitleBar;

    private void OnActualThemeChanged(FrameworkElement sender, object args)
    {
        RenderTasks();
        UpdateSelectedButtons();
    }

    private void OnTasksChanged(object? sender, PropertyChangedEventArgs e) => RenderTasks();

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
        taskRows ??= new KeyedRows<QueueRowItem, TaskRowView>(
            TasksListHost, item => item.MediaId, CreateTaskRow, UpdateTaskRow, row => row.Root);
        taskRows.Show(tasks.Items);
    }

    private TaskRowView CreateTaskRow(QueueRowItem item)
    {
        var stack = new StackPanel { Spacing = 4 };
        var title = new TextBlock { FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        var status = new TextBlock { FontSize = 12, Foreground = BrowseBrushes.Get(this, "BrowseTextSecondaryBrush") };
        var bar = new ProgressBar { Maximum = 1 };
        stack.Children.Add(title);
        stack.Children.Add(status);
        stack.Children.Add(bar);
        var btn = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = null,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(6),
            Content = stack
        };
        var mediaId = item.MediaId;
        btn.Click += async (_, _) =>
        {
            TasksFlyout.Hide();
            var media = Host.Services.Provider.GetRequiredService<IMediaItemRepository>().Find(mediaId);
            if (media is not null)
                await Host.OpenPathAsync(media.Path, XamlRoot, openTranslationPanel: true);
        };
        return new TaskRowView(btn, title, status, bar);
    }

    private static void UpdateTaskRow(TaskRowView row, QueueRowItem item)
    {
        row.Title.Text = item.Title;
        row.Status.Text = item.StatusText;
        row.Bar.Value = item.Progress;
    }

    private sealed record TaskRowView(Button Root, TextBlock Title, TextBlock Status, ProgressBar Bar);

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
                    Motion.Navigate(ContentFrame, typeof(SettingsPage));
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

    private void UpdateSelectedButtons()
    {
        var page = current?.Page;
        SetSelected(HomeButton, page == PageKey.Home);
        SetSelected(RecentButton, page == PageKey.Recent);
        SetSelected(MoviesButton, page == PageKey.Movies);
        SetSelected(TvButton, page == PageKey.Tv);
        SetSelected(SettingsButton, page == PageKey.Settings);
    }

    private void SetSelected(Button button, bool selected)
    {
        button.Background = selected ? BrowseBrushes.Get(this, "BrowseSelectedBrush") : null;
        button.BorderBrush = selected ? BrowseBrushes.Get(this, "BrowseAccentBrush") : null;
        button.BorderThickness = new Thickness(selected ? 3 : 0, 0, 0, 0);
    }

    private void OnToggleNavigation(object sender, RoutedEventArgs e)
    {
        collapsed = !collapsed;
        NavigationWidth.Width = new GridLength(collapsed ? 56 : 208);
        HomeLabel.Visibility = RecentLabel.Visibility = MoviesLabel.Visibility = TvLabel.Visibility =
            SettingsLabel.Visibility = GroupName.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnHome(object sender, RoutedEventArgs e) => Host.MainWindow.Navigator.Navigate(new PageRequest(PageKey.Home), true);
    private void OnRecent(object sender, RoutedEventArgs e) => Host.MainWindow.Navigator.Navigate(new PageRequest(PageKey.Recent), true);
    private void OnMovies(object sender, RoutedEventArgs e) => Host.MainWindow.Navigator.Navigate(new PageRequest(PageKey.Movies), true);
    private void OnTv(object sender, RoutedEventArgs e) => Host.MainWindow.Navigator.Navigate(new PageRequest(PageKey.Tv), true);
    private void OnSettings(object sender, RoutedEventArgs e) => Host.MainWindow.Navigator.Navigate(new PageRequest(PageKey.Settings), true);

    private async void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        Host.MainWindow.Gamepad.MarkOtherInput();
        var control = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreKeyStates.Down);
        if (VirtualKeyMap.ToChord(e.Key, control) is not { } key ||
            !KeyboardBindings.Default.TryGetValue(key, out var command) ||
            command.Action is not (InputAction.OpenFile or InputAction.Back or InputAction.Search))
            return;
        e.Handled = true;
        if (command.Action == InputAction.OpenFile)
            await OpenFileAsync();
        else if (command.Action == InputAction.Search)
            OpenSearch();
        else if (command.Action == InputAction.Back)
        {
            if (!FocusDriver.ClosePopup(XamlRoot))
                Host.MainWindow.Navigator.GoBack();
        }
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
                FocusDriver.Move(XamlRoot, command.Direction, ShellRoot, FocusContent);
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

    private void OpenSearch() => SearchFlyoutHost.ShowAt(SearchButton);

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
