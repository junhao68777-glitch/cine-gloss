using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;

namespace CineGloss.App.Windows.Pages;

public sealed partial class TitleDetailPage : Page
{
    private readonly LibraryChanges changes;
    private readonly TranslationQueue queue;
    private readonly ReloadThrottle throttle;
    private TitleDetailViewModel? viewModel;

    public TitleDetailPage()
    {
        var services = ((App)Application.Current).Services.Provider;
        changes = services.GetRequiredService<LibraryChanges>();
        queue = services.GetRequiredService<TranslationQueue>();
        throttle = new ReloadThrottle(services.GetRequiredService<ITimerFactory>(), TimeSpan.FromSeconds(1), Refresh);
        InitializeComponent();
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

    private void Refresh()
    {
        if (viewModel is null)
            return;

        viewModel.Reload();
        MissingMessage.Visibility = viewModel.Exists ? Visibility.Collapsed : Visibility.Visible;
        DetailScroll.Visibility = viewModel.Exists ? Visibility.Visible : Visibility.Collapsed;
        if (!viewModel.Exists)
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

        PrimaryButton.Content = viewModel.PrimaryLabel;
        PrimaryButton.IsEnabled = viewModel.Primary is not null;
        FromStartButton.Visibility = viewModel.FromStart is not null ? Visibility.Visible : Visibility.Collapsed;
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
}
