using System.ComponentModel;
using CineGloss.App.Windows.Input;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Input;
using CineGloss.Core.Library;
using CineGloss.App.Windows.Files;
using CineGloss.Presentation.Navigation;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Shell;
using Microsoft.Extensions.DependencyInjection;
using DispatcherQueuePriority = Microsoft.UI.Dispatching.DispatcherQueuePriority;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI;
using CoreKeyStates = Windows.UI.Core.CoreVirtualKeyStates;

namespace CineGloss.App.Windows.Pages;

public sealed partial class ShellPage : Page, IGamepadHandler
{
    private static readonly SolidColorBrush SelectedBackground = new(Color.FromArgb(255, 249, 251, 255));
    private static readonly SolidColorBrush SelectedStripe = new(Color.FromArgb(255, 39, 94, 189));
    private static readonly SolidColorBrush Transparent = new(Color.FromArgb(0, 0, 0, 0));
    private static App Host => (App)Application.Current;
    private readonly TranslationTasksViewModel tasks;
    private static readonly PageKey[] Sections = [PageKey.Home, PageKey.Recent, PageKey.Movies, PageKey.Tv, PageKey.Settings];
    private PageRequest? current;
    private bool collapsed;
    private bool picking;

    public ShellPage()
    {
        InitializeComponent();
        tasks = Host.Services.Provider.GetRequiredService<TranslationTasksViewModel>();
        tasks.PropertyChanged += OnTasksChanged;
        RenderTasks();
        FocusDriver.Track(TasksFlyout);
        FocusDriver.Track(SearchFlyoutHost);
        SearchPanel.TitleSelected += OnSearchTitleSelected;
        SearchPanel.CloseRequested += (_, _) => SearchFlyoutHost.Hide();
        ShellRoot.AddHandler(PointerPressedEvent, new PointerEventHandler(OnOtherPointerInput), true);
        ShellRoot.AddHandler(PointerMovedEvent, new PointerEventHandler(OnOtherPointerInput), true);
    }

    internal UIElement TitleBarElement => ShellTitleBar;

    private void OnTasksChanged(object? sender, PropertyChangedEventArgs e) => RenderTasks();

    private void RenderTasks()
    {
        TasksButton.Visibility = tasks.IsVisible ? Visibility.Visible : Visibility.Collapsed;
        TasksBadgeText.Text = tasks.BadgeText;
        TasksListHost.Children.Clear();
        foreach (var item in tasks.Items)
        {
            var stack = new StackPanel { Spacing = 4 };
            stack.Children.Add(new TextBlock { Text = item.Title, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            stack.Children.Add(new TextBlock { Text = item.StatusText, FontSize = 12, Foreground = new SolidColorBrush(Color.FromArgb(255, 78, 92, 112)) });
            stack.Children.Add(new ProgressBar { Maximum = 1, Value = item.Progress });
            var btn = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = Transparent,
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
            TasksListHost.Children.Add(btn);
        }
    }

    internal void ShowContent(PageRequest request)
    {
        if (current != request)
        {
            switch (request.Page)
            {
                case PageKey.Home:
                    ContentFrame.Navigate(typeof(HomePage));
                    break;
                case PageKey.Recent:
                    ContentFrame.Navigate(typeof(RecentPage));
                    break;
                case PageKey.Movies:
                    ContentFrame.Navigate(typeof(LibraryWallPage), MediaKind.Movie);
                    break;
                case PageKey.Tv:
                    ContentFrame.Navigate(typeof(LibraryWallPage), MediaKind.Tv);
                    break;
                case PageKey.Detail:
                    ContentFrame.Navigate(typeof(TitleDetailPage), request.TitleId ?? 0L);
                    break;
                case PageKey.Settings:
                    ContentFrame.Navigate(typeof(SettingsPage));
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
        SetSelected(HomeButton, request.Page == PageKey.Home);
        SetSelected(RecentButton, request.Page == PageKey.Recent);
        SetSelected(MoviesButton, request.Page == PageKey.Movies);
        SetSelected(TvButton, request.Page == PageKey.Tv);
        SetSelected(SettingsButton, request.Page == PageKey.Settings);
    }

    private static void SetSelected(Button button, bool selected)
    {
        button.Background = selected ? SelectedBackground : Transparent;
        button.BorderBrush = selected ? SelectedStripe : Transparent;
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
