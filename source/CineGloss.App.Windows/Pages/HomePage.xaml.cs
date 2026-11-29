using CineGloss.App.Windows.Controls;
using CineGloss.Core.Library;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Navigation;
using CineGloss.Presentation.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CineGloss.App.Windows.Pages;

public sealed partial class HomePage : Page
{
    private readonly HomeViewModel viewModel;
    private readonly LibraryChanges changes;
    private readonly TranslationQueue queue;
    private readonly ReloadThrottle throttle;

    public HomePage()
    {
        var services = ((App)Application.Current).Services.Provider;
        viewModel = services.GetRequiredService<HomeViewModel>();
        changes = services.GetRequiredService<LibraryChanges>();
        queue = services.GetRequiredService<TranslationQueue>();
        throttle = new ReloadThrottle(services.GetRequiredService<ITimerFactory>(), TimeSpan.FromSeconds(1), Refresh);
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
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

    internal void Refresh()
    {
        viewModel.Reload();
        var empty = viewModel.IsLibraryEmpty;
        EmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        ContentState.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        if (empty)
            return;

        ContinueRow.Children.Clear();
        foreach (var item in viewModel.ContinueWatching)
        {
            var card = new WideCard { Item = item, Width = 256 };
            card.Activated += OnContinueActivated;
            ContinueRow.Children.Add(card);
        }
        ContinueSection.Visibility = viewModel.ContinueWatching.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        PopulatePosters(MoviesRow, MoviesSection, viewModel.RecentMovies);
        PopulatePosters(ShowsRow, ShowsSection, viewModel.RecentShows);
    }

    private void PopulatePosters(StackPanel host, UIElement section, IReadOnlyList<PosterCardItem> items)
    {
        host.Children.Clear();
        foreach (var item in items)
        {
            var card = new PosterCard { Item = item };
            card.Activated += OnPosterActivated;
            host.Children.Add(card);
        }
        section.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnContinueActivated(object? sender, WideCardItem item) =>
        await ((App)Application.Current).OpenPathAsync(item.Path, XamlRoot);

    private void OnPosterActivated(object? sender, PosterCardItem item) =>
        ((App)Application.Current).MainWindow.Navigator.Navigate(new PageRequest(PageKey.Detail, item.TitleId), false);

    private void OnAllContinue(object sender, RoutedEventArgs e) =>
        ((App)Application.Current).MainWindow.Navigator.Navigate(new PageRequest(PageKey.Recent), true);

    private void OnAllMovies(object sender, RoutedEventArgs e) =>
        ((App)Application.Current).MainWindow.Navigator.Navigate(new PageRequest(PageKey.Movies), true);

    private void OnAllShows(object sender, RoutedEventArgs e) =>
        ((App)Application.Current).MainWindow.Navigator.Navigate(new PageRequest(PageKey.Tv), true);

    private async void OnOpen(object sender, RoutedEventArgs e) =>
        await ((App)Application.Current).MainWindow.Navigator.OpenFileAsync();

    private async void OnAddFolder(object sender, RoutedEventArgs e) =>
        await ((App)Application.Current).AddLibraryFolderAsync();
}
