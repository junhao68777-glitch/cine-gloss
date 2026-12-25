using System.Globalization;
using Android.Content;
using Android.Views;
using Android.Widget;
using AndroidX.SwipeRefreshLayout.Widget;
using CineGloss.App.Android.Shell;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Images;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.MediaServers;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Navigation;
using CineGloss.Presentation.Threading;
using ITimer = CineGloss.Presentation.Threading.ITimer;

namespace CineGloss.App.Android.Pages.Home;

internal sealed class HomePage : SwipeRefreshLayout, IBrowserPage
{
    private readonly HomeViewModel model;
    private readonly BitmapLoader images;
    private readonly MediaServerStates servers;
    private readonly SyncCoordinator sync;
    private readonly Action connect;
    private readonly Action addFolder;
    private readonly Action openFile;
    private readonly Action<long> detail;
    private readonly Action<string, bool> play;
    private readonly ScrollView scroll;
    private readonly LinearLayout column;
    private readonly ITimer heroTimer;
    private readonly ScrollTracker tracker = new();
    private readonly Dictionary<string, ScrollTracker> shelves = [];
    private CancellationTokenSource? imageRequests;
    private CancellationTokenSource? heroImageRequest;
    private FrameLayout? heroFrame;
    private FrameLayout? heroSlides;
    private LinearLayout? heroChoices;
    private HeroBanner? activeHeroBanner;
    private readonly List<(string MediaId, WideCard Card)> continueBindings = [];
    private readonly List<(long TitleId, PosterCard Card)> posterBindings = [];
    private int heroIndex;
    private bool selectedHeroManually;
    private bool released;
    private bool tablet;
    private int viewportWidth;
    private int safeTop;

    public HomePage(Context context, HomeViewModel model, BitmapLoader images,
        MediaServerStates servers, SyncCoordinator sync, ITimerFactory timers, Action connect, Action addFolder,
        Action openFile, Action<long> detail, Action<string, bool> play) : base(context)
    {
        this.model = model;
        this.images = images;
        this.servers = servers;
        this.sync = sync;
        this.connect = connect;
        this.addFolder = addFolder;
        this.openFile = openFile;
        this.detail = detail;
        this.play = play;
        heroTimer = timers.Create(TimeSpan.FromSeconds(9), repeating: true);
        heroTimer.Tick += (_, _) =>
        {
            if (model.Hero.Count > 1)
                SelectHero((heroIndex + 1) % model.Hero.Count, animate: true);
        };
        scroll = new ScrollView(context) { FillViewport = true, VerticalScrollBarEnabled = false };
        column = new LinearLayout(context) { Orientation = Orientation.Vertical };
        scroll.AddView(column);
        AddView(scroll);
        tracker.Attach(scroll);
        scroll.ScrollChange += (_, _) => Scrolled?.Invoke(this, EventArgs.Empty);
        SetColorSchemeColors(Palette.Accent.ToArgb());
        SetProgressBackgroundColorSchemeColor(Palette.PanelBackground.ToArgb());
        SetDistanceToTriggerSync(Dimens.Dp(context, Dimens.RefreshDistance));
        Refresh += (_, _) =>
        {
            sync.Refresh();
            Refreshing = sync.Status.IsScanning;
        };
    }

    public int ScrollOffset => scroll.ScrollY;
    public event EventHandler? Scrolled;

    public void SetViewport(int width, bool isTablet, int topInset)
    {
        if (viewportWidth == width && tablet == isTablet && safeTop == topInset)
            return;
        viewportWidth = width;
        tablet = isTablet;
        safeTop = topInset;
        if (IsAttachedToWindow)
            Render();
    }

    public PageState Capture() => new()
    {
        Position = tracker.Position,
        Shelves = shelves.Where(shelf => shelf.Value.Position is not null)
            .ToDictionary(shelf => shelf.Key, shelf => shelf.Value.Position!)
    };

    public void Restore(PageState state)
    {
        tracker.Position = state.Position;
        foreach (var (name, position) in state.Shelves)
            Shelf(name).Position = position;
    }

    private ScrollTracker Shelf(string name)
    {
        if (!shelves.TryGetValue(name, out var shelf))
            shelves[name] = shelf = new ScrollTracker(horizontal: true);
        return shelf;
    }

    public void Reload()
    {
        model.Reload();
        Render();
    }

    public void RefreshStatus()
    {
        var oldHero = model.Hero.Select(h => h.Path ?? h.TitleId?.ToString() ?? h.BigTitle).ToArray();
        var oldContinue = model.ContinueWatching.Select(c => c.MediaId).ToArray();
        var oldShows = model.RecentShows.Select(s => s.TitleId).ToArray();
        var oldMovies = model.RecentMovies.Select(m => m.TitleId).ToArray();
        model.Reload();

        if (!oldHero.SequenceEqual(model.Hero.Select(h => h.Path ?? h.TitleId?.ToString() ?? h.BigTitle)) ||
            !oldContinue.SequenceEqual(model.ContinueWatching.Select(c => c.MediaId)) ||
            !oldShows.SequenceEqual(model.RecentShows.Select(s => s.TitleId)) ||
            !oldMovies.SequenceEqual(model.RecentMovies.Select(m => m.TitleId)))
        {
            Render();
            return;
        }

        if (activeHeroBanner is not null && heroIndex >= 0 && heroIndex < model.Hero.Count)
        {
            var fixture = model.Hero[heroIndex];
            var summary = model.RecentMovies.Concat(model.RecentShows).FirstOrDefault(item => item.TitleId == fixture.TitleId);
            var offline = fixture.Remaining == "服务器离线" || summary?.IsOffline == true;
            var metadata = fixture.CanPlay
                ? new[] { fixture.LocalTitle, fixture.Meta.FirstOrDefault(text => text.StartsWith("第 ", StringComparison.Ordinal)),
                    offline ? null : fixture.Remaining }.OfType<string>()
                : new[] { fixture.LocalTitle }.Concat(fixture.Meta).OfType<string>();
            activeHeroBanner.SetMetaText(string.Join(" · ", metadata));
        }

        var continueMap = model.ContinueWatching.ToDictionary(c => c.MediaId, StringComparer.Ordinal);
        foreach (var (id, card) in continueBindings)
        {
            if (continueMap.TryGetValue(id, out var item))
                card.SetBadge(item.Status);
        }

        var posterMap = model.RecentShows.Concat(model.RecentMovies).ToDictionary(p => p.TitleId);
        foreach (var (id, card) in posterBindings)
        {
            if (posterMap.TryGetValue(id, out var item))
                card.SetBadge(item.Status);
        }
    }

    public void Release()
    {
        released = true;
        heroTimer.Dispose();
        CancelImages();
    }

    protected override void OnWindowVisibilityChanged(ViewStates visibility)
    {
        base.OnWindowVisibilityChanged(visibility);
        if (heroTimer is null || released)
            return;
        if (visibility == ViewStates.Visible)
            StartHeroTimer();
        else
            heroTimer.Stop();
    }

    private void StartHeroTimer()
    {
        if (Motion.Enabled && model.Hero.Count > 1 && !selectedHeroManually && WindowVisibility == ViewStates.Visible)
            heroTimer.Start();
    }

    private void CancelImages()
    {
        CancelHeroImage();
        imageRequests?.Cancel();
        imageRequests?.Dispose();
        imageRequests = null;
    }

    private void CancelHeroImage()
    {
        heroImageRequest?.Cancel();
        heroImageRequest?.Dispose();
        heroImageRequest = null;
    }

    private void Render()
    {
        heroTimer.Stop();
        CancelImages();
        continueBindings.Clear();
        posterBindings.Clear();
        activeHeroBanner = null;
        imageRequests = new CancellationTokenSource();
        tracker.Clear();
        foreach (var shelf in shelves.Values)
            shelf.Clear();
        column.RemoveAllViews();
        column.SetPadding(0, 0, 0, Dimens.Dp(Context!, Dimens.Space28));
        if (!sync.Status.IsScanning)
            Refreshing = false;
        var context = Context!;
        if (model.IsLibraryEmpty)
        {
            column.AddView(new FirstUsePage(context, connect, addFolder, openFile), new LinearLayout.LayoutParams(LayoutParams.MatchParent, 0, 1)
            {
                TopMargin = safeTop + Dimens.Dp(context, Dimens.IconButtonSize)
            });
            return;
        }

        if (model.Hero.Count == 0)
        {
            column.SetPadding(0, safeTop + Dimens.Dp(context, Dimens.IconButtonSize), 0, Dimens.Dp(context, Dimens.Space24));
            var state = BrowseViews.LibraryState(context, servers, sync, connect, addFolder);
            column.AddView(state, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
            return;
        }

        AddHero();
        if (model.ContinueWatching.Count > 0)
        {
            var (row, shelf) = AddShelf("继续观看");
            foreach (var item in model.ContinueWatching)
                shelf.Add(item.MediaId, AddContinueCard(row, item, item != model.ContinueWatching[^1]));
            shelf.Restore();
        }
        AddPosters("最近添加的电视剧", model.RecentShows);
        AddPosters("最近添加的电影", model.RecentMovies);
        tracker.Restore();
    }

    private void AddHero()
    {
        var context = Context!;
        var height = Dimens.Dp(context, tablet ? Dimens.TabletHomeHeroHeight : Dimens.PhoneHomeHeroHeight);
        heroFrame = new FrameLayout(context);
        column.AddView(heroFrame, new LinearLayout.LayoutParams(LayoutParams.MatchParent, height));
        tracker.Add("hero", heroFrame);
        heroSlides = new FrameLayout(context);
        heroFrame.AddView(heroSlides, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        heroChoices = new LinearLayout(context);
        heroChoices.SetGravity(GravityFlags.End | GravityFlags.CenterVertical);
        if (model.Hero.Count > 1)
            heroFrame.AddView(heroChoices, new FrameLayout.LayoutParams(LayoutParams.WrapContent,
                Dimens.Dp(context, Dimens.Space32), GravityFlags.End | GravityFlags.Bottom)
            {
                RightMargin = Dimens.Dp(context, tablet ? Dimens.TabletPageMargin : Dimens.PhonePageMargin),
                BottomMargin = Dimens.Dp(context, tablet ? Dimens.Space40 : Dimens.Space18)
            });
        SelectHero(Math.Min(heroIndex, model.Hero.Count - 1), animate: false);
        StartHeroTimer();
    }

    private void SelectHero(int index, bool animate)
    {
        var context = Context!;
        heroIndex = index;
        CancelHeroImage();
        heroImageRequest = new CancellationTokenSource();
        var fixture = model.Hero[index];
        var hero = new HeroBanner(context);
        var summary = model.RecentMovies.Concat(model.RecentShows).FirstOrDefault(item => item.TitleId == fixture.TitleId);
        var offline = fixture.Remaining == "服务器离线" || summary?.IsOffline == true;
        hero.SetTablet(tablet);
        var metadata = fixture.CanPlay
            ? new[] { fixture.LocalTitle, fixture.Meta.FirstOrDefault(text => text.StartsWith("第 ", StringComparison.Ordinal)),
                offline ? null : fixture.Remaining }.OfType<string>()
            : new[] { fixture.LocalTitle }.Concat(fixture.Meta).OfType<string>();
        hero.SetContent(null, fixture.Eyebrow, fixture.BigTitle, string.Join(" · ", metadata), offline);
        hero.PrimaryAction.Tone = fixture.CanPlay && offline ? ButtonTone.Secondary : ButtonTone.Primary;
        hero.PrimaryAction.SetIcon(fixture.CanPlay ? (offline ? Resource.Drawable.ic_wifioff : Resource.Drawable.ic_play) : null);
        hero.PrimaryAction.Label = fixture.CanPlay ? offline ? "服务器离线" : "继续播放" : "详情";
        hero.PrimaryAction.SetButtonEnabled(!fixture.CanPlay || !offline);
        hero.PrimaryAction.Click += (_, _) =>
        {
            if (fixture.Path is { } path)
                Play(path);
            else if (fixture.TitleId is { } id)
                detail(id);
        };
        hero.SecondaryAction.Label = "详情";
        hero.SecondaryAction.Visibility = fixture.CanPlay && fixture.TitleId is not null ? ViewStates.Visible : ViewStates.Gone;
        hero.SecondaryAction.Click += (_, _) =>
        {
            if (fixture.TitleId is { } id)
                detail(id);
        };
        var frame = heroSlides!;
        var previous = frame.ChildCount > 0 ? frame.GetChildAt(frame.ChildCount - 1) : null;
        frame.RemoveAllViews();
        if (animate && previous is not null)
        {
            previous.Animate()?.Cancel();
            previous.Alpha = 1f;
            previous.Visibility = ViewStates.Visible;
            previous.ImportantForAccessibility = ImportantForAccessibility.NoHideDescendants;
            frame.AddView(previous);
            hero.Alpha = 0;
        }
        frame.AddView(hero, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        if (hero.Alpha == 0)
        {
            hero.Animate()!.Alpha(1f).SetDuration(Motion.HeroTransition).Start();
            hero.PostDelayed(() =>
            {
                if (previous!.Parent == frame && frame.IndexOfChild(previous) < frame.IndexOfChild(hero))
                    frame.RemoveView(previous);
            }, Motion.HeroTransition);
        }
        var height = heroFrame!.LayoutParameters!.Height;
        activeHeroBanner = hero;
        _ = images.BindAsync(fixture.ImagePath, BrowseViews.Width(context, viewportWidth), height,
            hero.SetBackdrop, heroImageRequest.Token);
        RenderHeroChoices();
    }

    private void RenderHeroChoices()
    {
        var row = heroChoices!;
        row.RemoveAllViews();
        var context = Context!;
        var touchHeight = Dimens.Dp(context, Dimens.Space32);
        for (var index = 0; index < model.Hero.Count; index++)
        {
            var choice = index;
            var selected = choice == heroIndex;
            var button = new FrameLayout(context)
            {
                ContentDescription = $"大图 {choice + 1}",
                Clickable = true,
                Focusable = true,
                Selected = selected
            };
            var dot = new View(context)
            {
                Background = ControlHelpers.Shape(context, selected ? Palette.Text : Palette.SecondaryText, Dimens.PillRadius)
            };
            button.AddView(dot, new FrameLayout.LayoutParams(Dimens.Dp(context, selected ? Dimens.Space20 : Dimens.Space6),
                Dimens.Dp(context, Dimens.Space6), GravityFlags.Center));
            button.Click += (_, _) =>
            {
                selectedHeroManually = true;
                heroTimer.Stop();
                SelectHero(choice, animate: choice != heroIndex);
            };
            row.AddView(button, new LinearLayout.LayoutParams(
                Dimens.Dp(context, selected ? Dimens.Space20 : Dimens.Space6), touchHeight)
            {
                LeftMargin = choice == 0 ? 0 : Dimens.Dp(context, Dimens.Space6)
            });
        }
    }

    private View AddContinueCard(LinearLayout row, WideCardItem item, bool hasNext)
    {
        var context = Context!;
        var width = Dimens.Dp(context, tablet ? Dimens.TabletContinueCardWidth : Dimens.ContinueCardWidth);
        var height = (int)MathF.Round(width / Dimens.WideCardRatio);
        var card = new WideCard(context);
        card.SetImageWidth(width);
        card.SetOffline(item.IsOffline);
        card.SetBadge(item.Status);
        var subtitle = string.Join(" · ", new[] { item.Detail.Split(" · ").LastOrDefault(), item.Footer }.Where(value => !string.IsNullOrEmpty(value)));
        card.SetContent(null, item.Title, subtitle, (float)item.Progress);
        card.Click += (_, _) => Play(item.Path);
        continueBindings.Add((item.MediaId, card));
        row.AddView(card, new LinearLayout.LayoutParams(width, LayoutParams.WrapContent)
        {
            RightMargin = hasNext ? Dimens.Dp(context, tablet ? Dimens.Space18 : Dimens.Space12) : 0
        });
        _ = images.BindAsync(item.ImagePath, width, height,
            drawable => card.SetContent(drawable, item.Title, subtitle, (float)item.Progress), imageRequests!.Token);
        return card;
    }

    private void AddPosters(string title, IReadOnlyList<PosterCardItem> posters)
    {
        if (posters.Count == 0)
            return;

        var (row, shelf) = AddShelf(title);
        var context = Context!;
        var width = Dimens.Dp(context, tablet ? Dimens.TabletPosterWidth : Dimens.PhonePosterWidth);
        var height = BrowseViews.PosterHeight(width);
        foreach (var item in posters)
        {
            var card = new PosterCard(context);
            card.SetImageWidth(width);
            BrowseViews.BindPoster(card, item);
            card.Click += (_, _) => detail(item.TitleId);
            posterBindings.Add((item.TitleId, card));
            shelf.Add(item.TitleId.ToString(CultureInfo.InvariantCulture), card);
            row.AddView(card, new LinearLayout.LayoutParams(width, LayoutParams.WrapContent)
            {
                RightMargin = item != posters[^1] ? Dimens.Dp(context, tablet ? Dimens.Space18 : Dimens.Space12) : 0
            });
            _ = images.BindAsync(item.ImagePath, width, height, card.SetPoster, imageRequests!.Token);
        }
        shelf.Restore();
    }

    private (LinearLayout Row, ScrollTracker Shelf) AddShelf(string title)
    {
        var context = Context!;
        var margin = Dimens.Dp(context, tablet ? Dimens.TabletPageMargin : Dimens.PhonePageMargin);
        var section = new SectionHeader(context);
        section.SetContent(title);
        section.SetPadding(margin, Dimens.Dp(context, Dimens.Space20), margin, Dimens.Dp(context, Dimens.Space10));
        column.AddView(section);
        tracker.Add(title, section);
        var horizontal = new HorizontalScrollView(context) { HorizontalScrollBarEnabled = false };
        var row = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        row.SetPadding(margin, 0, margin, 0);
        horizontal.AddView(row);
        column.AddView(horizontal);
        var shelf = Shelf(title);
        shelf.Attach(horizontal);
        return (row, shelf);
    }

    private void Play(string path) => play(path, false);
}
