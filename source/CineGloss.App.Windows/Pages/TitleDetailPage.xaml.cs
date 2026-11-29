using System.Globalization;
using CineGloss.App.Windows.Controls;
using CineGloss.App.Windows.Input;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Navigation;
using CineGloss.Presentation.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using Windows.Foundation;
using Windows.UI;

namespace CineGloss.App.Windows.Pages;

public sealed partial class TitleDetailPage : Page, IGamepadSwitchTarget, IGamepadTarget
{
    private readonly LibraryChanges changes;
    private readonly TranslationQueue queue;
    private readonly IMetadataService metadata;
    private readonly ReloadThrottle throttle;
    private TitleDetailViewModel? viewModel;
    private bool dialogOpen;

    public TitleDetailPage()
    {
        var services = ((App)Application.Current).Services.Provider;
        changes = services.GetRequiredService<LibraryChanges>();
        queue = services.GetRequiredService<TranslationQueue>();
        metadata = services.GetRequiredService<IMetadataService>();
        throttle = new ReloadThrottle(services.GetRequiredService<ITimerFactory>(), TimeSpan.FromSeconds(1), Refresh);
        InitializeComponent();
        ConfigureBackdropBrushes();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        var titleId = e.Parameter is long id ? id : 0L;
        var services = ((App)Application.Current).Services.Provider;
        viewModel = new TitleDetailViewModel(
            titleId,
            services.GetRequiredService<ILibraryRepository>(),
            services.GetRequiredService<IWatchHistoryRepository>(),
            services.GetRequiredService<LibraryImages>(),
            queue.StatusOf);
        Refresh();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        changes.Changed += OnSourceChanged;
        queue.Changed += OnTranslationChanged;
        Refresh();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        changes.Changed -= OnSourceChanged;
        queue.Changed -= OnTranslationChanged;
        throttle.Dispose();
    }

    private void OnSourceChanged(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(throttle.Request);
    private void OnTranslationChanged(object? sender, TranslationChanged e) => DispatcherQueue.TryEnqueue(throttle.Request);

    private void ConfigureBackdropBrushes()
    {
        var contentBrush = (SolidColorBrush)Application.Current.Resources["BrowseContentBrush"];
        var tint = contentBrush.Color;
        BackdropAcrylic.Fill = new AcrylicBrush
        {
            TintColor = tint,
            TintOpacity = 0.6,
            FallbackColor = Color.FromArgb(204, tint.R, tint.G, tint.B)
        };
        var fade = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1)
        };
        fade.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0, tint.R, tint.G, tint.B), Offset = 0 });
        fade.GradientStops.Add(new GradientStop { Color = tint, Offset = 1 });
        BackdropFade.Fill = fade;
    }

    private void Refresh()
    {
        if (viewModel is null)
            return;

        viewModel.Reload();
        MissingMessage.Visibility = viewModel.Exists ? Visibility.Collapsed : Visibility.Visible;
        DetailScroll.Visibility = viewModel.Exists ? Visibility.Visible : Visibility.Collapsed;
        if (!viewModel.Exists)
            return;

        RenderHeader();
        RenderTechTags();
        RenderSeasonsAndEpisodes();
        RenderFiles();
    }

    private void RenderHeader()
    {
        if (viewModel is null)
            return;

        TitleText.Text = viewModel.Title;
        InfoLineText.Text = viewModel.InfoLine;
        OverviewText.Text = viewModel.Overview ?? string.Empty;
        OverviewText.Visibility = string.IsNullOrWhiteSpace(viewModel.Overview) ? Visibility.Collapsed : Visibility.Visible;
        PosterPlaceholder.Text = string.IsNullOrWhiteSpace(viewModel.Title) ? "?" : viewModel.Title[..1];

        if (!string.IsNullOrWhiteSpace(viewModel.PosterPath))
        {
            PosterImage.Source = new BitmapImage { DecodePixelWidth = 400, UriSource = new Uri(viewModel.PosterPath) };
            PosterImage.Visibility = Visibility.Visible;
            PosterPlaceholder.Visibility = Visibility.Collapsed;
        }
        else
        {
            PosterImage.Source = null;
            PosterImage.Visibility = Visibility.Collapsed;
            PosterPlaceholder.Visibility = Visibility.Visible;
        }

        if (!string.IsNullOrWhiteSpace(viewModel.BackdropPath))
        {
            BackdropImage.Source = new BitmapImage { DecodePixelWidth = 780, UriSource = new Uri(viewModel.BackdropPath) };
            BackdropHost.Visibility = Visibility.Visible;
        }
        else
        {
            BackdropImage.Source = null;
            BackdropHost.Visibility = Visibility.Collapsed;
        }

        PrimaryButton.Content = viewModel.PrimaryLabel;
        PrimaryButton.IsEnabled = viewModel.Primary is not null;
        FromStartButton.Visibility = viewModel.FromStart is not null ? Visibility.Visible : Visibility.Collapsed;
        RematchButton.Content = viewModel.RematchLabel;
    }

    private void RenderTechTags()
    {
        TechTagsRow.Children.Clear();
        if (viewModel is null || viewModel.TechTags.Count == 0)
        {
            TechTagsRow.Visibility = Visibility.Collapsed;
            return;
        }

        var cardBrush = (Brush)Application.Current.Resources["BrowseCardBrush"];
        var dividerBrush = (Brush)Application.Current.Resources["BrowseDividerBrush"];
        var secondaryBrush = (Brush)Application.Current.Resources["BrowseTextSecondaryBrush"];
        foreach (var tag in viewModel.TechTags)
        {
            TechTagsRow.Children.Add(new Border
            {
                Background = cardBrush,
                BorderBrush = dividerBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 3, 8, 3),
                Child = new TextBlock { Text = tag, FontSize = 12, Foreground = secondaryBrush }
            });
        }
        TechTagsRow.Visibility = Visibility.Visible;
    }

    private void RenderSeasonsAndEpisodes()
    {
        SeasonTabs.Children.Clear();
        if (viewModel is null || viewModel.Kind != MediaKind.Tv || viewModel.Seasons.Count == 0)
        {
            EpisodesSection.Visibility = Visibility.Collapsed;
            return;
        }

        var selectedBrush = (Brush)Application.Current.Resources["BrowseSelectedBrush"];
        var cardBrush = (Brush)Application.Current.Resources["BrowseCardBrush"];
        var accentBrush = (Brush)Application.Current.Resources["BrowseAccentBrush"];
        var dividerBrush = (Brush)Application.Current.Resources["BrowseDividerBrush"];

        foreach (var season in viewModel.Seasons)
        {
            var isSelected = season == viewModel.SelectedSeason;
            var btn = new Button
            {
                Content = string.Create(CultureInfo.InvariantCulture, $"第 {season} 季"),
                Tag = season,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(14, 6, 14, 6),
                Background = isSelected ? selectedBrush : cardBrush,
                BorderBrush = isSelected ? accentBrush : dividerBrush,
                BorderThickness = new Thickness(isSelected ? 2 : 1)
            };
            btn.Click += OnSeasonTabClick;
            SeasonTabs.Children.Add(btn);
        }

        EpisodesGrid.ItemsSource = viewModel.Episodes;
        EpisodesSection.Visibility = Visibility.Visible;
    }

    private void RenderFiles()
    {
        if (viewModel is null || viewModel.Files.Count == 0)
        {
            FilesSection.Visibility = Visibility.Collapsed;
            return;
        }
        FilesGrid.ItemsSource = viewModel.Files;
        FilesSection.Visibility = Visibility.Visible;
    }

    private void OnSeasonTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int season } && viewModel?.SelectSeason(season) == true)
            RenderSeasonsAndEpisodes();
    }

    bool IGamepadSwitchTarget.TrySwitch(int amount)
    {
        if (viewModel is null || viewModel.Kind != MediaKind.Tv || viewModel.Seasons.Count < 2)
            return false;
        if (viewModel.SwitchSeason(amount))
            RenderSeasonsAndEpisodes();
        return true;
    }

    bool IGamepadTarget.TryConfirm(DependencyObject focused) => false;

    bool IGamepadTarget.TryMore(DependencyObject focused)
    {
        _ = OpenRematchDialogAsync();
        return true;
    }

    private async void OnPrimaryClick(object sender, RoutedEventArgs e)
    {
        if (viewModel?.Primary is { } action)
            await ((App)Application.Current).OpenPathAsync(action.Path, XamlRoot, fromStart: action.FromStart);
    }

    private async void OnFromStartClick(object sender, RoutedEventArgs e)
    {
        if (viewModel?.FromStart is { } action)
            await ((App)Application.Current).OpenPathAsync(action.Path, XamlRoot, fromStart: true);
    }

    private async void OnCardActivated(object? sender, WideCardItem item) =>
        await ((App)Application.Current).OpenPathAsync(item.Path, XamlRoot, fromStart: false);

    private async void OnRematchClick(object sender, RoutedEventArgs e) =>
        await OpenRematchDialogAsync();

    private async Task OpenRematchDialogAsync()
    {
        if (dialogOpen || viewModel is null || !viewModel.Exists)
            return;
        dialogOpen = true;
        try
        {
            var vm = new RematchViewModel(viewModel.TitleId, viewModel.Kind, viewModel.Title, metadata);
            var dialog = new RematchDialog(vm) { XamlRoot = XamlRoot, RequestedTheme = ActualTheme };
            await dialog.ShowAsync();
            if (dialog.RequestedSettings)
                ((App)Application.Current).MainWindow.Navigator.Navigate(new PageRequest(PageKey.Settings), true);
            else if (dialog.Matched)
                Refresh();
        }
        finally
        {
            dialogOpen = false;
        }
    }
}
