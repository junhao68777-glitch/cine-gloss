using System.ComponentModel;
using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.LocalFiles;
using CineGloss.App.Android.Pages.Connect;
using CineGloss.App.Android.Pages.Detail;
using CineGloss.App.Android.Pages.Home;
using CineGloss.App.Android.Pages.Library;
using CineGloss.App.Android.Pages.Recent;
using CineGloss.App.Android.Pages.Search;
using CineGloss.App.Android.Pages.Settings;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Images;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.MediaServers;
using CineGloss.Presentation.Navigation;
using CineGloss.Presentation.Recent;
using CineGloss.Presentation.Settings;
using CineGloss.Presentation.Shell;
using CineGloss.Presentation.Threading;
using HomeViewModel = CineGloss.Presentation.Library.HomeViewModel;

namespace CineGloss.App.Android.Shell;

internal interface IBrowserPage
{
    void SetViewport(int width, bool tablet, int topInset);
    void Reload();
    void RefreshStatus();
    void Release();
    PageState Capture();
    /// <summary>How far the page has scrolled, so that the banner can leave with its content.</summary>
    int ScrollOffset { get; }
    event EventHandler? Scrolled;
    /// <summary>Call before the first Reload.</summary>
    void Restore(PageState state);
}

internal sealed class PageHost : FrameLayout
{
    private static readonly PageKey[] PhoneTabs = [PageKey.Home, PageKey.Movies, PageKey.Recent, PageKey.Settings];
    private static readonly PageKey[] TabletTabs = [PageKey.Home, PageKey.Movies, PageKey.Tv, PageKey.Recent, PageKey.Settings];
    private readonly NavigationStack navigation = new();
    private readonly AppServices services;
    private readonly SyncCoordinator sync;
    private readonly ScanIndicatorViewModel scan;
    private readonly ServerNoticeViewModel notice;
    private readonly ReleaseUpdateViewModel updates;
    private readonly MediaServerStates servers;
    private readonly LocalGrantStates grantStates;
    private readonly LibraryChanges changes;
    private readonly TranslationQueue queue;
    private readonly TranslationStatusCache statusCache;
    private readonly TranslationTasksViewModel tasks;
    private readonly ReloadThrottle statusThrottle;
    private readonly IUiDispatcher dispatcher;
    private readonly BitmapLoader images;
    private readonly LinearLayout layout;
    private readonly FrameLayout pages;
    private readonly FrameLayout overlay;
    private readonly TopNav topNav;
    private readonly NavBar bottomNav;
    private readonly IconButton detailBack;
    private readonly PillButton scanning;
    private readonly TranslationTasksBadge tasksBadge;
    private readonly TranslationTasksPopover tasksPopover;
    private readonly ScanSourcesPopover scanPopover;
    private readonly FrameLayout moreMenuLayer;
    private readonly LinearLayout moreMenuCard;
    private readonly Action openFileAction;
    private readonly Action addFolderAction;
    private readonly Action<long> repickFolderAction;
    private readonly NoticeBanner banner;
    private readonly Ui.Controls.Toast toast;
    private View? current;
    private IOverlayPage? activeOverlay;
    private View? activeOverlayView;
    private Ui.Controls.Dialog? confirmDialog;
    private MediaKind phoneLibrary = MediaKind.Movie;
    private int topInset;
    private int bottomInset;
    private int keyboardInset;
    private int lastBannerHeight;
    private BannerKind bannerKind;
    private bool tablet;
    private bool reloadPosted;
    private bool released;

    public PageHost(Context context, AppServices services, bool tablet, Action openFileAction, Action addFolderAction,
        Action<long> repickFolderAction) : base(context)
    {
        this.services = services;
        this.tablet = tablet;
        this.openFileAction = openFileAction;
        this.addFolderAction = addFolderAction;
        this.repickFolderAction = repickFolderAction;
        sync = services.Get<SyncCoordinator>();
        scan = services.Get<ScanIndicatorViewModel>();
        notice = services.Get<ServerNoticeViewModel>();
        updates = services.Get<ReleaseUpdateViewModel>();
        servers = services.Get<MediaServerStates>();
        grantStates = services.Get<LocalGrantStates>();
        changes = services.Get<LibraryChanges>();
        queue = services.Get<TranslationQueue>();
        statusCache = services.Get<TranslationStatusCache>();
        tasks = services.Get<TranslationTasksViewModel>();
        dispatcher = services.Get<IUiDispatcher>();
        statusThrottle = new ReloadThrottle(services.Get<ITimerFactory>(), TimeSpan.FromSeconds(1), RefreshCurrentStatus);
        images = new BitmapLoader(context);
        SetBackgroundColor(Palette.Background);

        layout = new LinearLayout(context) { Orientation = Orientation.Vertical };
        topNav = new TopNav(context);
        topNav.SetItems(["首页", "电影", "电视剧", "最近观看"], 0);
        topNav.BackClick += (_, _) => Back();
        topNav.MoreClick += (_, _) => ToggleMoreMenu();
        topNav.SearchClick += (_, _) => OpenSearch();
        topNav.SettingsClick += (_, _) => Navigate(new PageRequest(PageKey.Settings), fromMenu: true);
        topNav.SelectionChanged += (_, i) => Navigate(new PageRequest(TabletTabs[i]), fromMenu: true);
        pages = new FrameLayout(context);
        bottomNav = new NavBar(context);
        bottomNav.SetItems(
        [
            (Resource.Drawable.ic_home, "首页"),
            (Resource.Drawable.ic_film, "媒体库"),
            (Resource.Drawable.ic_clock, "最近观看"),
            (Resource.Drawable.ic_gear, "设置")
        ], 0);
        bottomNav.SelectionChanged += (_, i) =>
        {
            var page = PhoneTabs[i] == PageKey.Movies && phoneLibrary == MediaKind.Tv ? PageKey.Tv : PhoneTabs[i];
            Navigate(new PageRequest(page), fromMenu: true);
        };
        AddView(layout, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));

        scanning = new PillButton(context) { Label = "同步中", Tone = ButtonTone.Sort };
        scanning.SetIcon(Resource.Drawable.ic_refresh);
        topNav.SetStatus(scanning);
        scanning.Click += (_, _) => ToggleScanPopover();
        tasksBadge = new TranslationTasksBadge(context);
        tasksBadge.Click += (_, _) => ToggleTasksPopover();
        topNav.SetStatus(tasksBadge);
        tasksPopover = new TranslationTasksPopover(
            context,
            key => OpenTranslation(key.MediaId, key.TrackId),
            DismissTasksPopover);
        scanPopover = new ScanSourcesPopover(context, DismissScanPopover);
        banner = new NoticeBanner(context) { Visibility = ViewStates.Gone };
        banner.Action.Click += (_, _) =>
        {
            if (bannerKind == BannerKind.Update)
                DownloadUpdate();
            else
                ReconnectExpiredServer();
        };
        banner.Close.Click += (_, _) => updates.DismissBanner();
        banner.LayoutChange += OnBannerLayoutChanged;
        toast = new Ui.Controls.Toast(context) { ImportantForAccessibility = ImportantForAccessibility.No };
        // Bottom to top: the page, the banner, then the navigation the banner scrolls under.
        pages.AddView(banner, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent, GravityFlags.Top));
        pages.AddView(topNav, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent, GravityFlags.Top));
        detailBack = new IconButton(context);
        detailBack.SetBackdrop(true);
        detailBack.SetIcon(Resource.Drawable.ic_back, "返回");
        detailBack.Click += (_, _) => Back();
        var touch = Dimens.Dp(context, Dimens.IconButtonSize);
        pages.AddView(detailBack, new FrameLayout.LayoutParams(touch, touch, GravityFlags.Top | GravityFlags.Start)
        {
            LeftMargin = Dimens.Dp(context, Dimens.Space8)
        });
        layout.AddView(pages, new LinearLayout.LayoutParams(LayoutParams.MatchParent, 0, 1));
        layout.AddView(bottomNav, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
        AddView(toast);
        overlay = new FrameLayout(context) { Visibility = ViewStates.Gone };
        AddView(overlay, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        AddView(tasksPopover, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        AddView(scanPopover, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));

        moreMenuLayer = new FrameLayout(context) { Visibility = ViewStates.Gone, Clickable = true };
        moreMenuLayer.Click += (_, _) => DismissMoreMenu();
        moreMenuCard = new LinearLayout(context) { Orientation = Orientation.Vertical };
        var menuBg = ControlHelpers.Shape(context, Palette.MenuBackground, 14);
        menuBg.SetStroke(Dimens.Dp(context, 1), global::Android.Graphics.Color.Argb(26, 255, 255, 255));
        moreMenuCard.Background = menuBg;
        moreMenuCard.Elevation = Dimens.Dp(context, 18);
        var menuPad = Dimens.Dp(context, 6);
        moreMenuCard.SetPadding(menuPad, menuPad, menuPad, menuPad);
        moreMenuCard.AddView(MakeMoreMenuItem(context, "打开文件", () => { DismissMoreMenu(); openFileAction(); }));
        moreMenuCard.AddView(MakeMoreMenuItem(context, "添加文件夹", () => { DismissMoreMenu(); addFolderAction(); }));
        moreMenuLayer.AddView(moreMenuCard, new FrameLayout.LayoutParams(Dimens.Dp(context, 190), LayoutParams.WrapContent,
            GravityFlags.Top | GravityFlags.End));
        AddView(moreMenuLayer, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));

        changes.Changed += OnLibraryChanged;
        servers.Changed += OnLibraryChanged;
        grantStates.Changed += OnLibraryChanged;
        sync.StateChanged += OnLibraryChanged;
        sync.Completed += OnSyncCompleted;
        scan.PropertyChanged += OnIndicatorsChanged;
        notice.PropertyChanged += OnIndicatorsChanged;
        updates.PropertyChanged += OnUpdateChanged;
        tasks.PropertyChanged += OnTasksChanged;
        queue.Changed += OnQueueChanged;
        ShowCurrent();
    }

    public event EventHandler? BackStateChanged;

    public bool CanHandleBack => moreMenuLayer.Visibility == ViewStates.Visible || tasksPopover.IsOpen ||
        scanPopover.IsOpen || activeOverlay is not null || confirmDialog is not null ||
        navigation.CanGoBack || current is SettingsPage { HasBackAction: true };

    public void Navigate(PageRequest request, bool fromMenu = false)
    {
        SaveCurrentState(request);
        DismissMoreMenu();
        DismissTasksPopover();
        CloseOverlay();
        DismissConfirm();
        DismissScanPopover();
        navigation.Navigate(request, fromMenu);
        ShowCurrent();
    }

    public void SetTabletLayout(bool value)
    {
        tablet = value;
        PlaceContent();
    }

    public void OnForeground()
    {
        statusCache.Clear();
        RefreshCurrentStatus();
        sync.OnForeground();
    }

    public void ShowToast(string message) => toast.Show(message);

    public void Back()
    {
        if (confirmDialog is not null)
        {
            DismissConfirm();
            return;
        }
        if (moreMenuLayer.Visibility == ViewStates.Visible)
        {
            DismissMoreMenu();
            return;
        }
        if (tasksPopover.IsOpen)
        {
            DismissTasksPopover();
            return;
        }
        if (scanPopover.IsOpen)
        {
            DismissScanPopover();
            return;
        }
        if (activeOverlay is not null)
        {
            activeOverlay.Back();
            return;
        }
        if (current is SettingsPage settings && settings.HandleBack())
            return;
        if (!navigation.GoBack())
            return;
        var state = navigation.CurrentState;
        ShowCurrent();
        if (state?.SearchQuery is { } query)
            OpenSearch(query, state.SearchPosition);
    }

    // A search result leads to the detail page, so coming back reopens the search as it was.
    private void SaveCurrentState(PageRequest next)
    {
        var state = (current as IBrowserPage)?.Capture() ?? new PageState();
        if (next.Page == PageKey.Detail && activeOverlayView is SearchPage search)
            state = state with { SearchQuery = search.Query, SearchPosition = search.Position };
        navigation.SaveState(state);
    }

    public void OpenConnection(ServerConnectRequest request)
    {
        DismissScanPopover();
        CloseOverlay();
        var page = new ConnectServerPage(Context!, services.Get<ConnectServerViewModel>(), CloseOverlay);
        activeOverlay = page;
        activeOverlayView = page;
        overlay.Visibility = ViewStates.Visible;
        overlay.AddView(page, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        PlaceContent();
        _ = page.StartAsync(request);
        BackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void OpenRematch(long titleId, MediaKind kind, string query)
    {
        DismissScanPopover();
        CloseOverlay();
        var page = new RematchPage(
            Context!,
            services.CreateRematch(titleId, kind, query),
            services.Get<RemoteThumbnails>(),
            CloseOverlay,
            () =>
            {
                (current as IBrowserPage)?.Reload();
                toast.Show("已更新资料");
            },
            () => Navigate(new PageRequest(PageKey.Settings) { OpenLibrarySettings = true }));
        activeOverlay = page;
        activeOverlayView = page;
        overlay.Visibility = ViewStates.Visible;
        overlay.AddView(page, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        PlaceContent();
        BackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void CloseOverlay()
    {
        if (activeOverlay is null)
            return;
        var closing = activeOverlay;
        var closingView = activeOverlayView;
        activeOverlay = null;
        activeOverlayView = null;
        closing.Close();
        if (closingView is not null)
            overlay.RemoveView(closingView);
        overlay.Visibility = ViewStates.Gone;
        BackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void SelectKind(MediaKind kind)
    {
        phoneLibrary = kind;
        Navigate(new PageRequest(kind == MediaKind.Tv ? PageKey.Tv : PageKey.Movies), fromMenu: true);
    }

    private void OpenDetail(long id) => Navigate(new PageRequest(PageKey.Detail, id));
    private void Connect() => OpenConnection(new ServerConnectRequest());
    private async void Play(string path, bool fromStart)
    {
        if (Context is global::Android.App.Activity activity)
            await services.OpenPlaybackAsync(activity, path, fromStart, toast.Show,
                () => Navigate(new PageRequest(PageKey.Settings) { OpenLibrarySettings = true }));
    }

    private async void OpenTranslation(string mediaId, string? trackId)
    {
        if (Context is global::Android.App.Activity activity)
            await services.OpenTranslationAsync(activity, mediaId, trackId, toast.Show,
                () => Navigate(new PageRequest(PageKey.Settings) { OpenLibrarySettings = true }));
    }

    private void ReconnectExpiredServer()
    {
        var expired = servers.All.Where(server => server.State == ServerState.Expired).ToArray();
        if (expired.Length == 1 && services.Get<IMediaServerRepository>().Find(expired[0].Id) is { } server)
            OpenConnection(new ServerConnectRequest(server));
        else
            Navigate(new PageRequest(PageKey.Settings) { OpenLibrarySettings = true });
    }

    private void ShowCurrent()
    {
        var request = navigation.Current;
        var context = Context!;
        ReplacePage(request.Page switch
        {
            PageKey.Home => new HomePage(context, services.Get<HomeViewModel>(), images,
                servers, sync, services.Get<ITimerFactory>(), Connect, addFolderAction, openFileAction, OpenDetail, Play),
            PageKey.Movies or PageKey.Tv => CreateWall(context, request.Page),
            PageKey.Recent => new RecentPage(context, services.Get<RecentViewModel>(), images, Play, ShowConfirm, toast.Show),
            PageKey.Detail when request.TitleId is { } id => new TitleDetailPage(context, services.CreateDetail(id), images, Play, OpenTranslation, OpenRematch),
            PageKey.Settings => new SettingsPage(context, services, tablet, OpenConnection,
                request.OpenLibrarySettings ? "media" : null,
                addFolder: addFolderAction, repickFolder: repickFolderAction, showToast: toast.Show),
            _ => new EmptyState(context)
        }, navigation.CurrentState);
    }

    private PosterWallPage CreateWall(Context context, PageKey key)
    {
        phoneLibrary = key == PageKey.Tv ? MediaKind.Tv : MediaKind.Movie;
        return new PosterWallPage(context, services.CreatePosterWall(phoneLibrary), phoneLibrary, servers,
            images, sync, Connect, addFolderAction, OpenDetail, SelectKind, ToggleScanPopover, ToggleTasksPopover, () => OpenSearch());
    }

    public void ReplacePage(View next, PageState? state = null)
    {
        CloseOverlay();
        DismissConfirm();
        DismissScanPopover();
        if (current is SettingsPage priorSettings)
            priorSettings.BackStateChanged -= OnBackStateChanged;
        if (current is IBrowserPage priorPage)
        {
            priorPage.Scrolled -= OnPageScrolled;
            priorPage.Release();
        }
        if (current is not null)
            pages.RemoveView(current);
        current = next;
        banner.TranslationY = 0;
        if (state is not null)
            (next as IBrowserPage)?.Restore(state);
        if (next is SettingsPage settings)
            settings.BackStateChanged += OnBackStateChanged;
        pages.AddView(next, 0, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        PlaceContent();
        (current as IBrowserPage)?.Reload();
        RefreshIndicators();
        if (current is IBrowserPage browser)
        {
            browser.Scrolled += OnPageScrolled;
            OnPageScrolled(browser, EventArgs.Empty);
        }
        BackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnPageScrolled(object? sender, EventArgs args) =>
        banner.TranslationY = -((current as IBrowserPage)?.ScrollOffset ?? 0);

    private void OnBackStateChanged(object? sender, EventArgs args) => BackStateChanged?.Invoke(this, EventArgs.Empty);

    public override WindowInsets? OnApplyWindowInsets(WindowInsets? insets)
    {
        if (insets is null)
            return base.OnApplyWindowInsets(insets);
        var bars = insets.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.DisplayCutout());
        var keyboard = insets.GetInsets(WindowInsets.Type.Ime());
        topInset = bars.Top;
        bottomInset = bars.Bottom;
        keyboardInset = keyboard.Bottom;
        layout.SetPadding(bars.Left, 0, bars.Right, bars.Bottom);
        PlaceContent();
        return insets;
    }

    protected override void OnSizeChanged(int w, int h, int oldw, int oldh)
    {
        base.OnSizeChanged(w, h, oldw, oldh);
        // Some pages replace child views when the viewport changes. Let the current layout pass finish first.
        Post(() =>
        {
            if (!released)
                PlaceContent();
        });
    }

    private void PlaceContent()
    {
        var context = Context!;
        var page = navigation.Current.Page;
        var showTopNav = (current is IBrowserPage or SettingsPage) && (tablet || page == PageKey.Home);
        topNav.Visibility = showTopNav ? ViewStates.Visible : ViewStates.Gone;
        topNav.SetMode(tablet, tablet && page == PageKey.Detail);
        topNav.SetTopInset(topInset);
        topNav.SetMinimumHeight(Dimens.Dp(context, Dimens.IconButtonSize) + topInset);
        topNav.SetSettingsSelected(page == PageKey.Settings);
        topNav.SetShowMore(page == PageKey.Home);
        topNav.Select(Array.IndexOf(TabletTabs, page));
        scanning.Visibility = scan.IsScanning && (page == PageKey.Home || (tablet && page is PageKey.Movies or PageKey.Tv))
            ? ViewStates.Visible : ViewStates.Gone;
        tasksBadge.Bind(tasks);
        tasksBadge.Visibility = tasks.IsVisible && (tablet || page == PageKey.Home)
            ? ViewStates.Visible : ViewStates.Gone;
        if (current is PosterWallPage wall)
        {
            wall.SetTasks(tasks, show: !tablet);
        }

        UpdateScanBadge();

        bottomNav.Visibility = tablet || page == PageKey.Detail ? ViewStates.Gone : ViewStates.Visible;
        bottomNav.SetBottomInset(bottomInset);
        bottomNav.Select(Array.IndexOf(PhoneTabs, page == PageKey.Tv ? PageKey.Movies : page));
        detailBack.Visibility = !tablet && page == PageKey.Detail && current is TitleDetailPage ? ViewStates.Visible : ViewStates.Gone;
        var detailBackLayout = (FrameLayout.LayoutParams)detailBack.LayoutParameters!;
        if (detailBackLayout.TopMargin != topInset)
        {
            detailBackLayout.TopMargin = topInset;
            detailBack.LayoutParameters = detailBackLayout;
        }

        var contentWidth = Math.Max(0, Width - layout.PaddingLeft - layout.PaddingRight);
        var topOffset = topInset + (showTopNav ? Dimens.Dp(context, Dimens.IconButtonSize) : 0);
        var margin = Dimens.Dp(context, tablet ? Dimens.TabletPageMargin : Dimens.PhonePageMargin);
        var bannerVisible = banner.Visibility == ViewStates.Visible;
        var bannerHeight = 0;
        if (bannerVisible)
        {
            if (contentWidth > margin * 2)
            {
                banner.Measure(
                    MeasureSpec.MakeMeasureSpec(contentWidth - margin * 2, MeasureSpecMode.Exactly),
                    MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified));
                bannerHeight = banner.MeasuredHeight;
            }
            else
            {
                bannerHeight = lastBannerHeight;
            }
        }
        lastBannerHeight = bannerHeight;
        var bannerTop = topInset + Dimens.Dp(context, tablet ? 60 : page switch
        {
            PageKey.Home => 54,
            PageKey.Detail => 56,
            _ => Dimens.Space8
        });
        // On pages with a heading the banner sits above it and pushes it down; elsewhere it lies over the artwork.
        var pageTopInset = bannerVisible && bannerHeight > 0 && page is PageKey.Movies or PageKey.Tv or PageKey.Recent
            ? bannerTop + bannerHeight + Dimens.Dp(context, tablet
                ? Dimens.Space22 - Dimens.TabletHeadingOffset
                : Dimens.Space14 - Dimens.PhoneLibraryHeadingOffset)
            : topInset;
        if (current is IBrowserPage browserPage)
            browserPage.SetViewport(contentWidth, tablet, pageTopInset);
        if (current is SettingsPage settings)
        {
            settings.SetTabletLayout(tablet);
            settings.SetPadding(0, topInset + (tablet ? Dimens.Dp(context, Dimens.TabletHeadingOffset) : 0), 0, 0);
        }

        var bannerLayout = (FrameLayout.LayoutParams)banner.LayoutParameters!;
        if (bannerLayout.TopMargin != bannerTop || bannerLayout.LeftMargin != margin || bannerLayout.RightMargin != margin)
        {
            bannerLayout.SetMargins(margin, bannerTop, margin, 0);
            banner.LayoutParameters = bannerLayout;
        }
        toast.LayoutParameters = new FrameLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent,
            GravityFlags.Top | GravityFlags.CenterHorizontal) { TopMargin = topOffset + Dimens.Dp(Context!, Dimens.Space64) };

        var lowerInset = Math.Max(bottomInset, keyboardInset);
        overlay.SetBackgroundColor(activeOverlay is null ? global::Android.Graphics.Color.Transparent
            : tablet ? Palette.DialogScrim : Palette.Background);
        overlay.SetPadding(0, topInset, 0, lowerInset);
        activeOverlay?.LayoutFor(tablet, Height - topInset - lowerInset);
        tasksPopover.SetLayout(tablet, topOffset + Dimens.Dp(context, 6));
        scanPopover.SetLayout(tablet, topOffset + Dimens.Dp(context, 6));
        var menuLayout = (FrameLayout.LayoutParams)moreMenuCard.LayoutParameters!;
        menuLayout.TopMargin = topOffset + Dimens.Dp(context, 6);
        menuLayout.RightMargin = Dimens.Dp(context, tablet ? 84 : 12);
        moreMenuCard.LayoutParameters = menuLayout;
    }

    protected override void OnWindowVisibilityChanged(ViewStates visibility)
    {
        base.OnWindowVisibilityChanged(visibility);
        if (visibility == ViewStates.Visible && !released)
            RefreshCurrentStatus();
    }

    private void OnQueueChanged(object? sender, TranslationChanged e)
    {
        if (released || WindowVisibility != ViewStates.Visible)
            return;
        dispatcher.Post(() =>
        {
            if (!released && WindowVisibility == ViewStates.Visible)
                statusThrottle.Request();
        });
    }

    private void RefreshCurrentStatus()
    {
        if (released || WindowVisibility != ViewStates.Visible)
            return;
        (current as IBrowserPage)?.RefreshStatus();
    }

    private void OnTasksChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (released)
            return;
        dispatcher.Post(() =>
        {
            if (released)
                return;
            tasksBadge.Bind(tasks);
            var page = navigation.Current.Page;
            tasksBadge.Visibility = tasks.IsVisible && (tablet || page == PageKey.Home)
                ? ViewStates.Visible : ViewStates.Gone;
            if (current is PosterWallPage wall)
                wall.SetTasks(tasks, show: !tablet);
            UpdateScanBadge();
            if (tasksPopover.IsOpen)
                tasksPopover.Update(tasks.Items);
        });
    }

    private void ToggleMoreMenu()
    {
        if (moreMenuLayer.Visibility == ViewStates.Visible)
        {
            DismissMoreMenu();
            return;
        }
        DismissTasksPopover();
        DismissScanPopover();
        moreMenuLayer.Visibility = ViewStates.Visible;
        BackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void DismissMoreMenu()
    {
        if (moreMenuLayer.Visibility != ViewStates.Visible)
            return;
        moreMenuLayer.Visibility = ViewStates.Gone;
        BackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private static View MakeMoreMenuItem(Context context, string label, Action onClick)
    {
        var item = ControlHelpers.Text(context, label, TextRole.Body);
        TextStyles.ApplyFont(item, 14, 400);
        item.SetTextColor(Palette.SecondaryText);
        item.Gravity = GravityFlags.CenterVertical;
        item.SetPadding(Dimens.Dp(context, 12), 0, Dimens.Dp(context, 12), 0);
        item.Clickable = true;
        item.Focusable = true;
        item.Background = ControlHelpers.Shape(context, global::Android.Graphics.Color.Transparent, 9);
        ControlHelpers.AddPressFeedback(item);
        item.Click += (_, _) => onClick();
        item.LayoutParameters = new LinearLayout.LayoutParams(LayoutParams.MatchParent, Dimens.Dp(context, 48));
        return item;
    }

    private void ToggleTasksPopover()
    {
        if (tasksPopover.IsOpen)
            DismissTasksPopover();
        else if (tasks.IsVisible)
        {
            DismissScanPopover();
            tasksPopover.Show(tasks.Items);
            BackStateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void DismissTasksPopover()
    {
        if (!tasksPopover.IsOpen)
            return;
        tasksPopover.Hide();
        BackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnLibraryChanged(object? sender, EventArgs args) => dispatcher.Post(() =>
    {
        if (reloadPosted || released)
            return;
        reloadPosted = true;
        Post(() =>
        {
            reloadPosted = false;
            if (released)
                return;
            (current as IBrowserPage)?.Reload();
            (activeOverlayView as SearchPage)?.Refresh();
        });
    });

    private void OnBannerLayoutChanged(object? sender, LayoutChangeEventArgs e)
    {
        var height = banner.Visibility == ViewStates.Visible ? e.Bottom - e.Top : 0;
        if (height != lastBannerHeight)
        {
            lastBannerHeight = height;
            Post(() =>
            {
                if (!released)
                    PlaceContent();
            });
        }
    }

    private void OnSyncCompleted(object? sender, string message)
    {
        if (!released)
            toast.ShowWhenIdle(message);
    }

    private void OnIndicatorsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(scan.IsScanning) or nameof(notice.ExpiredText))
            RefreshIndicators();
        if (e.PropertyName is nameof(scan.Sources) or nameof(scan.IsScanning) && scanPopover.IsOpen)
            scanPopover.Update(scan.Sources, scan.IsScanning);
    }

    private void OnUpdateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!released && e.PropertyName == nameof(updates.IsBannerVisible))
            RefreshIndicators();
    }

    private void DownloadUpdate()
    {
        if (updates.DownloadUrl is { } url && !ExternalLinks.TryOpen(Context!, url))
            toast.Show(ExternalLinks.NoAppMessage);
    }

    private void RefreshIndicators()
    {
        bannerKind = BrowseBanner.Choose(navigation.Current.Page, notice.ExpiredText is not null, updates.IsBannerVisible);
        banner.Visibility = bannerKind == BannerKind.None ? ViewStates.Gone : ViewStates.Visible;
        if (bannerKind == BannerKind.Expired)
            banner.SetStatus(notice.ExpiredText!, Resource.Drawable.ic_server, Palette.ExpiredBanner, "去重新登录");
        else if (bannerKind == BannerKind.Update)
            banner.SetStatus(updates.Title, Resource.Drawable.ic_info, Palette.UpdateBanner, "下载更新", closable: true);
        PlaceContent();
    }

    private void ShowConfirm(string title, string message, string action, Action confirmed)
    {
        if (confirmDialog is not null)
            return;
        var context = Context!;
        confirmDialog = new Ui.Controls.Dialog(context);
        confirmDialog.SetContent(title, message);
        var cancel = new PillButton(context) { Label = "取消", Tone = ButtonTone.Secondary };
        cancel.Click += (_, _) => DismissConfirm();
        var accept = new PillButton(context) { Label = action, Tone = ButtonTone.Danger };
        accept.Click += (_, _) =>
        {
            DismissConfirm();
            confirmed();
        };
        confirmDialog.AddAction(cancel);
        confirmDialog.AddAction(accept);
        AddView(confirmDialog, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        BackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void DismissConfirm()
    {
        if (confirmDialog is null)
            return;
        RemoveView(confirmDialog);
        confirmDialog = null;
        BackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ToggleScanPopover()
    {
        if (scanPopover.IsOpen)
        {
            DismissScanPopover();
            return;
        }
        DismissMoreMenu();
        DismissTasksPopover();
        scanPopover.Show(scan.Sources, scan.IsScanning);
        BackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void DismissScanPopover()
    {
        if (!scanPopover.IsOpen)
            return;
        scanPopover.Hide();
        BackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OpenSearch(string? query = null, ScrollAnchor? position = null)
    {
        DismissMoreMenu();
        DismissTasksPopover();
        DismissScanPopover();
        CloseOverlay();
        var page = new SearchPage(Context!, services.Get<SearchViewModel>(), images, OpenDetail, CloseOverlay);
        activeOverlay = page;
        activeOverlayView = page;
        overlay.Visibility = ViewStates.Visible;
        overlay.AddView(page, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        PlaceContent();
        page.Start(query, showKeyboard: query is null, position);
        BackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    // On a phone the badge shares its row with the task badge, so it drops the text.
    private void UpdateScanBadge()
    {
        var iconOnly = !tablet && tasks.IsVisible;
        scanning.SetIconOnly(iconOnly);
        (current as PosterWallPage)?.SetScanning(scan.IsScanning && !tablet, iconOnly);
    }

    public void Release()
    {
        released = true;
        DismissTasksPopover();
        CloseOverlay();
        DismissScanPopover();
        statusThrottle.Dispose();
        if (current is IBrowserPage browser)
        {
            browser.Scrolled -= OnPageScrolled;
            browser.Release();
        }
        changes.Changed -= OnLibraryChanged;
        servers.Changed -= OnLibraryChanged;
        grantStates.Changed -= OnLibraryChanged;
        sync.StateChanged -= OnLibraryChanged;
        banner.LayoutChange -= OnBannerLayoutChanged;
        sync.Completed -= OnSyncCompleted;
        if (current is SettingsPage settings)
            settings.BackStateChanged -= OnBackStateChanged;
        scan.PropertyChanged -= OnIndicatorsChanged;
        notice.PropertyChanged -= OnIndicatorsChanged;
        updates.PropertyChanged -= OnUpdateChanged;
        tasks.PropertyChanged -= OnTasksChanged;
        queue.Changed -= OnQueueChanged;
    }
}

internal static class BrowseViews
{
    public static int Width(Context context, int measuredWidth) => measuredWidth > 0 ? measuredWidth :
        context.Resources?.DisplayMetrics?.WidthPixels ?? Dimens.Dp(context, Dimens.PhonePageMargin);

    public static int PosterHeight(int width) => (int)MathF.Round(width * Dimens.PosterAspectHeight / Dimens.PosterAspectWidth);

    public static void BindPoster(PosterCard card, CineGloss.Presentation.Library.PosterCardItem item)
    {
        card.SetPoster(null);
        card.SetContent(item.Title, item.IsOffline ? "服务器离线" : item.Subtitle);
        card.SetOffline(item.IsOffline);
        card.SetBadge(item.Status);
        card.SetScore(item.RatingText);
    }

    public static View LibraryState(Context context, MediaServerStates servers, SyncCoordinator sync, Action connect, Action addFolder)
    {
        if (sync.Status.IsScanning)
        {
            var loading = new LinearLayout(context) { Orientation = Orientation.Vertical, ContentDescription = "正在同步媒体库" };
            var hero = new SkeletonBlock(context);
            loading.AddView(hero, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,
                Dimens.Dp(context, Dimens.PhoneDetailHeroHeight)));
            var row = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            for (var index = 0; index < 3; index++)
            {
                var card = new SkeletonBlock(context);
                row.AddView(card, new LinearLayout.LayoutParams(0,
                    PosterHeight(Dimens.Dp(context, Dimens.PhonePosterWidth)), 1)
                {
                    LeftMargin = Dimens.Dp(context, Dimens.Space4),
                    RightMargin = Dimens.Dp(context, Dimens.Space4)
                });
            }
            loading.AddView(row);
            return loading;
        }

        var empty = new EmptyState(context);
        var server = servers.All.FirstOrDefault(status => status.State == ServerState.Offline);
        if (server is not null)
        {
            empty.SetContent($"没能连上“{server.Name}”", "检查地址和端口，以及这台设备和服务器是否在同一个网络。");
            var retry = new PillButton(context) { Label = "重试" };
            retry.Click += (_, _) => sync.Refresh();
            empty.AddAction(retry);
        }
        else
        {
            empty.SetContent("媒体库还是空的", "连接媒体服务器或添加文件夹后，影片会出现在这里。");
            var button = new PillButton(context) { Label = "连接媒体服务器" };
            button.Click += (_, _) => connect();
            empty.AddAction(button);
            var folderButton = new PillButton(context) { Label = "添加文件夹", Tone = ButtonTone.Secondary };
            folderButton.Click += (_, _) => addFolder();
            empty.AddAction(folderButton);
        }
        return empty;
    }
}
