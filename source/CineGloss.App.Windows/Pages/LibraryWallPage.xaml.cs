using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Navigation;
using CineGloss.Presentation.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace CineGloss.App.Windows.Pages;

public sealed partial class LibraryWallPage : Page
{
    private readonly LibraryChanges changes;
    private readonly MediaServerStates serverStates;
    private readonly TranslationQueue queue;
    private readonly ReloadThrottle throttle;
    private PosterWallViewModel? viewModel;
    private static readonly PosterSort[] SortOrder = [PosterSort.AddedTime, PosterSort.Title, PosterSort.Year, PosterSort.Rating];
    private MediaKind kind = MediaKind.Movie;
    private bool syncingSort;

    public LibraryWallPage()
    {
        var services = ((App)Application.Current).Services.Provider;
        changes = services.GetRequiredService<LibraryChanges>();
        serverStates = services.GetRequiredService<MediaServerStates>();
        queue = services.GetRequiredService<TranslationQueue>();
        throttle = new ReloadThrottle(services.GetRequiredService<ITimerFactory>(), TimeSpan.FromSeconds(1), Refresh);
        InitializeComponent();
        SortSwitch.Items = ["最近添加", "片名", "年份", "评分"];
        SortSwitch.SelectionChanged += OnSortChanged;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        kind = e.Parameter is MediaKind k ? k : MediaKind.Movie;
        var services = ((App)Application.Current).Services.Provider;
        var choices = services.GetRequiredService<ISubtitleChoiceRepository>();
        viewModel = new PosterWallViewModel(
            kind,
            services.GetRequiredService<ILibraryRepository>(),
            services.GetRequiredService<LibraryImages>(),
            id => queue.StatusOf(id, choices.Find(id)?.TrackId), serverStates);

        PageTitle.Text = kind == MediaKind.Tv ? "电视剧" : "电影";
        EmptyMessage.Text = kind == MediaKind.Tv ? "还没有电视剧" : "还没有电影";
        syncingSort = true;
        SortSwitch.SelectedIndex = 0;
        syncingSort = false;
        Refresh();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        changes.Changed += OnSourceChanged;
        serverStates.Changed += OnSourceChanged;
        queue.Changed += OnTranslationChanged;
        Refresh();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        changes.Changed -= OnSourceChanged;
        serverStates.Changed -= OnSourceChanged;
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
        Render();
    }

    private void Render()
    {
        if (viewModel is null)
            return;
        PosterGrid.ItemsSource = viewModel.Items;
        var empty = viewModel.Items.Count == 0;
        EmptyMessage.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        PosterGrid.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        CountText.Text = $"{viewModel.Items.Count} 部";
        CountChip.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnSortChanged(object? sender, int index)
    {
        if (syncingSort || viewModel is null || index < 0 || index >= SortOrder.Length)
            return;
        viewModel.Sort = SortOrder[index];
        Render();
    }

    private void OnPosterActivated(object? sender, PosterCardItem item) =>
        ((App)Application.Current).MainWindow.Navigator.Navigate(new PageRequest(PageKey.Detail, item.TitleId), false);
}
