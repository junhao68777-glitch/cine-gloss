using CineGloss.App.Windows.Controls;
using CineGloss.App.Windows.Themes;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Navigation;
using CineGloss.Presentation.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;

namespace CineGloss.App.Windows.Pages;

public sealed partial class HomePage : Page, IBackdropPage
{
    /// <summary>UX-VIS-22: the large image moves on every 9 seconds with a 0.8 second crossfade.</summary>
    private static readonly TimeSpan HeroInterval = TimeSpan.FromSeconds(9);
    private static readonly TimeSpan HeroFade = TimeSpan.FromMilliseconds(800);
    /// <summary>UX-BRW-02: the shelves move up into the image's lower gradient.</summary>
    private const double ShelfOverlap = 110;

    private readonly HomeViewModel viewModel;
    private readonly LibraryChanges changes;
    private readonly MediaServerStates serverStates;
    private readonly TranslationQueue queue;
    private readonly ReloadThrottle throttle;
    private DispatcherQueueTimer? heroTimer;
    private Storyboard? heroFade;
    private IReadOnlyList<HeroItem> heroItems = [];
    private int heroIndex = -1;
    private bool heroFront;
    private bool heroPinned;

    public HomePage()
    {
        var services = ((App)Application.Current).Services.Provider;
        viewModel = services.GetRequiredService<HomeViewModel>();
        changes = services.GetRequiredService<LibraryChanges>();
        serverStates = services.GetRequiredService<MediaServerStates>();
        queue = services.GetRequiredService<TranslationQueue>();
        throttle = new ReloadThrottle(services.GetRequiredService<ITimerFactory>(), TimeSpan.FromSeconds(1), Refresh);
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        SizeChanged += (_, e) => ApplySize(e.NewSize);
    }

    public double ScrollOffset => ContentState.Visibility == Visibility.Visible ? ContentState.VerticalOffset : 0;

    public event EventHandler<double>? ScrollOffsetChanged;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        changes.Changed += OnSourceChanged;
        serverStates.Changed += OnSourceChanged;
        queue.Changed += OnTranslationChanged;
        Refresh();
        StartHeroTimer();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        changes.Changed -= OnSourceChanged;
        serverStates.Changed -= OnSourceChanged;
        queue.Changed -= OnTranslationChanged;
        throttle.Dispose();
        heroTimer?.Stop();
        heroFade?.Stop();
    }

    private void OnSourceChanged(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(throttle.Request);
    private void OnTranslationChanged(object? sender, TranslationChanged e) => DispatcherQueue.TryEnqueue(throttle.Request);

    private void OnViewChanged(object? sender, ScrollViewerViewChangedEventArgs e) =>
        ScrollOffsetChanged?.Invoke(this, ContentState.VerticalOffset);

    private void ApplySize(global::Windows.Foundation.Size size)
    {
        Hero.Height = Math.Clamp(size.Height * 0.68, 460, 720);
        HeroTitle.FontSize = Math.Clamp(size.Width * 0.054, 46, 80);
        HeroTitle.LineHeight = HeroTitle.FontSize * 0.95;
        HeroLogo.MaxWidth = Math.Min(520, size.Width * 0.42);
    }

    internal void Refresh()
    {
        viewModel.Reload();
        var empty = viewModel.IsLibraryEmpty;
        EmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        ContentState.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        if (empty)
        {
            ShowHero([]);
            return;
        }

        ShowHero(viewModel.Hero);
        ContinueRow.Children.Clear();
        foreach (var item in viewModel.ContinueWatching)
        {
            var card = new WideCard { Item = item, Layout = WideCardLayout.Overlay, Width = WideCard.OverlayWidth };
            card.Activated += OnContinueActivated;
            ContinueRow.Children.Add(card);
        }
        ContinueSection.Visibility = viewModel.ContinueWatching.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        PopulatePosters(ShowsRow, ShowsSection, viewModel.RecentShows);
        PopulatePosters(MoviesRow, MoviesSection, viewModel.RecentMovies);
    }

    private void PopulatePosters(StackPanel host, UIElement section, IReadOnlyList<PosterCardItem> items)
    {
        host.Children.Clear();
        foreach (var item in items)
        {
            var card = new PosterCard { Item = item, Width = PosterCard.RowWidth };
            card.Activated += OnPosterActivated;
            host.Children.Add(card);
        }
        section.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---- Large image (UX-BRW-01, UX-VIS-22) ----

    /// <summary>Keeps the current item across reloads (a translation tick must not restart the rotation).</summary>
    private void ShowHero(IReadOnlyList<HeroItem> items)
    {
        var current = heroIndex >= 0 && heroIndex < heroItems.Count ? heroItems[heroIndex] : null;
        heroItems = items;
        Hero.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Shelves.Margin = new Thickness(0, items.Count > 0 ? -ShelfOverlap : 104, 0, 0);
        if (items.Count == 0)
        {
            heroIndex = -1;
            return;
        }
        var keep = current is null ? -1 : FindHero(items, current);
        if (keep >= 0)
        {
            heroIndex = keep;
            RenderHeroText(items[keep]);
            RenderDots();
            return;
        }
        heroIndex = -1;
        SelectHero(0, animate: false);
    }

    private static int FindHero(IReadOnlyList<HeroItem> items, HeroItem item)
    {
        for (var i = 0; i < items.Count; i++)
        {
            if (items[i].TitleId == item.TitleId && items[i].MediaId == item.MediaId)
                return i;
        }
        return -1;
    }

    private void StartHeroTimer()
    {
        if (heroTimer is null)
        {
            heroTimer = DispatcherQueue.CreateTimer();
            heroTimer.Interval = HeroInterval;
            heroTimer.Tick += (_, _) =>
            {
                if (heroItems.Count > 1 && !heroPinned)
                    SelectHero((heroIndex + 1) % heroItems.Count, animate: true);
            };
        }
        if (!heroPinned)
            heroTimer.Start();
    }

    private void SelectHero(int index, bool animate)
    {
        if (index == heroIndex || index < 0 || index >= heroItems.Count)
            return;
        heroIndex = index;
        var item = heroItems[index];
        var incoming = heroFront ? HeroArtA : HeroArtB;
        var outgoing = heroFront ? HeroArtB : HeroArtA;
        heroFront = !heroFront;
        incoming.Source = string.IsNullOrWhiteSpace(item.ImagePath) ? null : new BitmapImage(new Uri(item.ImagePath));
        heroFade?.Stop();
        heroFade = null;
        if (!animate || Motion.IsReduced)
        {
            incoming.Opacity = 1;
            outgoing.Opacity = 0;
        }
        else
        {
            var board = new Storyboard();
            board.Children.Add(FadeTo(incoming, 1));
            board.Children.Add(FadeTo(outgoing, 0));
            heroFade = board;
            board.Begin();
        }
        Canvas.SetZIndex(incoming, 1);
        Canvas.SetZIndex(outgoing, 0);
        RenderHeroText(item);
        RenderDots();
    }

    private static DoubleAnimation FadeTo(UIElement element, double to)
    {
        var animation = new DoubleAnimation { To = to, Duration = HeroFade };
        Storyboard.SetTarget(animation, element);
        Storyboard.SetTargetProperty(animation, "Opacity");
        return animation;
    }

    private void RenderHeroText(HeroItem item)
    {
        HeroEyebrow.Text = item.Eyebrow;
        if (!string.IsNullOrWhiteSpace(item.LogoPath))
        {
            HeroLogo.Source = new BitmapImage(new Uri(item.LogoPath));
            HeroLogo.Visibility = Visibility.Visible;
            HeroTitle.Visibility = Visibility.Collapsed;
        }
        else
        {
            HeroLogo.Source = null;
            HeroLogo.Visibility = Visibility.Collapsed;
            HeroTitle.Visibility = Visibility.Visible;
        }
        HeroTitle.Text = item.BigTitle;
        AutomationNameFor(HeroLogo, item.BigTitle);
        HeroLocal.Text = item.LocalTitle ?? "";
        HeroLocal.Visibility = string.IsNullOrEmpty(item.LocalTitle) ? Visibility.Collapsed : Visibility.Visible;

        HeroMeta.Children.Clear();
        foreach (var part in item.Meta)
        {
            if (HeroMeta.Children.Count > 0)
                HeroMeta.Children.Add(MetaDot());
            HeroMeta.Children.Add(MetaCell(new TextBlock
            {
                Text = part,
                FontSize = 14,
                Foreground = Palette.Brush("CgSubBrush"),
                VerticalAlignment = VerticalAlignment.Center
            }));
        }
        if (item.Status is { Tone: not StatusTone.None } status)
        {
            if (HeroMeta.Children.Count > 0)
                HeroMeta.Children.Add(MetaDot());
            HeroMeta.Children.Add(MetaCell(new StatusChip { Status = status }));
        }
        HeroMeta.Visibility = HeroMeta.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        var progress = Math.Clamp(item.Progress, 0, 1);
        HeroProgressDone.Width = new GridLength(progress, GridUnitType.Star);
        HeroProgressRest.Width = new GridLength(1 - progress, GridUnitType.Star);
        HeroRemaining.Text = item.Remaining ?? "";
        HeroProgress.Visibility = item.CanPlay && progress > 0 ? Visibility.Visible : Visibility.Collapsed;
        HeroPlayButton.Visibility = item.CanPlay ? Visibility.Visible : Visibility.Collapsed;
        HeroInfoButton.Visibility = item.TitleId is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private static void AutomationNameFor(UIElement element, string name) =>
        element.SetValue(Microsoft.UI.Xaml.Automation.AutomationProperties.NameProperty, name);

    private static Grid MetaCell(UIElement content)
    {
        var cell = new Grid { Height = 24 };
        cell.Children.Add(content);
        return cell;
    }

    private static Grid MetaDot() => MetaCell(new Ellipse
    {
        Width = 3,
        Height = 3,
        Fill = Palette.Brush("CgFaintBrush"),
        VerticalAlignment = VerticalAlignment.Center
    });

    /// <summary>The current item's dot stretches into a short white bar; clicking a dot stops the rotation.</summary>
    private void RenderDots()
    {
        HeroDots.Visibility = heroItems.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        while (HeroDots.Children.Count > heroItems.Count)
            HeroDots.Children.RemoveAt(HeroDots.Children.Count - 1);
        while (HeroDots.Children.Count < heroItems.Count)
        {
            var index = HeroDots.Children.Count;
            var dot = new Button
            {
                Style = (Style)Application.Current.Resources["CgCardButtonStyle"],
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                UseSystemFocusVisuals = true,
                Content = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4) }
            };
            dot.Click += (_, _) =>
            {
                heroPinned = true;
                heroTimer?.Stop();
                SelectHero(index, animate: true);
            };
            AutomationNameFor(dot, $"第 {index + 1} 项");
            HeroDots.Children.Add(dot);
        }
        for (var i = 0; i < HeroDots.Children.Count; i++)
        {
            var dot = (Border)((Button)HeroDots.Children[i]).Content;
            var on = i == heroIndex;
            dot.Width = on ? 26 : 8;
            dot.Background = on ? Palette.Brush("CgTextBrush") : Palette.Brush("CgDotBrush");
        }
    }

    private async void OnHeroPlay(object sender, RoutedEventArgs e)
    {
        if (heroIndex >= 0 && heroIndex < heroItems.Count && heroItems[heroIndex].Path is { } path)
            await ((App)Application.Current).OpenPathAsync(path, XamlRoot);
    }

    private void OnHeroInfo(object sender, RoutedEventArgs e)
    {
        if (heroIndex >= 0 && heroIndex < heroItems.Count && heroItems[heroIndex].TitleId is { } titleId)
            ((App)Application.Current).MainWindow.Navigator.Navigate(new PageRequest(PageKey.Detail, titleId), false);
    }

    private async void OnContinueActivated(object? sender, WideCardItem item) =>
        await ((App)Application.Current).OpenPathAsync(item.Path, XamlRoot);

    private void OnPosterActivated(object? sender, PosterCardItem item) =>
        ((App)Application.Current).MainWindow.Navigator.Navigate(new PageRequest(PageKey.Detail, item.TitleId), false);

    private void OnAllMovies(object sender, RoutedEventArgs e) =>
        ((App)Application.Current).MainWindow.Navigator.Navigate(new PageRequest(PageKey.Movies), true);

    private void OnAllShows(object sender, RoutedEventArgs e) =>
        ((App)Application.Current).MainWindow.Navigator.Navigate(new PageRequest(PageKey.Tv), true);

    private async void OnOpen(object sender, RoutedEventArgs e) =>
        await ((App)Application.Current).MainWindow.Navigator.OpenFileAsync();

    private async void OnAddFolder(object sender, RoutedEventArgs e) =>
        await ((App)Application.Current).AddLibraryFolderAsync();

    private async void OnConnectServer(object sender, RoutedEventArgs e) =>
        await ConnectServerDialog.ShowAsync(XamlRoot);
}
