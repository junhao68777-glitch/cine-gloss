using Android.Content;
using Android.Views;
using Android.Widget;
using AndroidX.RecyclerView.Widget;
using AndroidX.SwipeRefreshLayout.Widget;
using CineGloss.App.Android.Shell;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Images;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Presentation.Library;

namespace CineGloss.App.Android.Pages.Library;

internal sealed class PosterWallPage : LinearLayout, IBrowserPage
{
    private readonly PosterWallViewModel model;
    private readonly MediaKind modelKind;
    private readonly MediaServerStates servers;
    private readonly SyncCoordinator sync;
    private readonly Action connect;
    private readonly TextView heading;
    private readonly CountPill count;
    private readonly PillButton sort;
    private readonly SegmentedControl segments;
    private readonly SwipeRefreshLayout refresh;
    private readonly RecyclerView grid;
    private readonly GridLayoutManager layout;
    private readonly PosterAdapter adapter;
    private readonly FrameLayout viewport;
    private View? empty;
    private readonly CancellationTokenSource lifetime = new();

    public PosterWallPage(Context context, PosterWallViewModel model, MediaKind kind, MediaServerStates servers,
        BitmapLoader images, SyncCoordinator sync, Action connect, Action<long> detail, Action<MediaKind> selectKind)
        : base(context)
    {
        this.model = model;
        modelKind = kind;
        this.servers = servers;
        this.sync = sync;
        this.connect = connect;
        Orientation = Orientation.Vertical;

        heading = ControlHelpers.Text(context, kind == MediaKind.Movie ? "电影" : "电视剧", TextRole.SectionTitle);
        AddView(heading);
        var tools = new LinearLayout(context);
        tools.SetGravity(GravityFlags.CenterVertical);
        segments = new SegmentedControl(context);
        segments.SetOptions(["电影", "电视剧"], kind == MediaKind.Movie ? 0 : 1);
        segments.SelectionChanged += (_, index) => selectKind(index == 0 ? MediaKind.Movie : MediaKind.Tv);
        tools.AddView(segments, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
        {
            RightMargin = Dimens.Dp(context, Dimens.Space8)
        });
        count = new CountPill(context);
        tools.AddView(count);
        tools.AddView(new Space(context), new LinearLayout.LayoutParams(0, 0, 1));
        sort = new PillButton(context) { Tone = ButtonTone.Secondary };
        sort.Click += (_, _) =>
        {
            model.Sort = model.Sort switch
            {
                PosterSort.AddedTime => PosterSort.Title,
                PosterSort.Title => PosterSort.Year,
                PosterSort.Year => PosterSort.Rating,
                _ => PosterSort.AddedTime
            };
            UpdateItems();
            grid!.ScrollToPosition(0);
        };
        tools.AddView(sort);
        AddView(tools);

        viewport = new FrameLayout(context);
        grid = new RecyclerView(context);
        layout = new GridLayoutManager(context, 3);
        adapter = new PosterAdapter(images, detail, lifetime.Token);
        grid.SetLayoutManager(layout);
        grid.SetAdapter(adapter);
        viewport.AddView(grid, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        refresh = new SwipeRefreshLayout(context);
        refresh.AddView(viewport);
        refresh.SetColorSchemeColors(Palette.Accent.ToArgb());
        refresh.SetProgressBackgroundColorSchemeColor(Palette.PanelBackground.ToArgb());
        refresh.SetDistanceToTriggerSync(Dimens.Dp(context, Dimens.RefreshDistance));
        refresh.SetOnChildScrollUpCallback(new ScrollCheck(grid));
        refresh.Refresh += (_, _) =>
        {
            sync.Refresh();
            refresh.Refreshing = sync.Status.IsScanning;
        };
        AddView(refresh, new LinearLayout.LayoutParams(LayoutParams.MatchParent, 0, 1)
        {
            TopMargin = Dimens.Dp(context, Dimens.Space12)
        });
    }

    public void SetViewport(int width, bool isTablet, int topInset)
    {
        var context = Context!;
        var margin = Dimens.Dp(context, isTablet ? Dimens.TabletPageMargin : Dimens.PhonePageMargin);
        SetPadding(margin, topInset + Dimens.Dp(context, Dimens.Space16), margin, 0);
        heading.Text = isTablet ? (modelKind == MediaKind.Movie ? "电影" : "电视剧") : "媒体库";
        segments.Visibility = isTablet ? ViewStates.Gone : ViewStates.Visible;
        var gap = Dimens.Dp(context, Dimens.Space8);
        var desired = Dimens.Dp(context, isTablet ? Dimens.TabletPosterWidth : Dimens.PhonePosterWidth);
        var available = Math.Max(1, BrowseViews.Width(context, width) - margin * 2);
        var span = isTablet ? Math.Max(1, (available + gap) / (desired + gap)) : 3;
        var cardWidth = Math.Max(1, Math.Min(desired, available / span - gap));
        if (layout.SpanCount != span)
            layout.SpanCount = span;
        adapter.SetWidth(cardWidth);
    }

    public void Reload()
    {
        model.Reload();
        UpdateItems();
    }

    public void Release()
    {
        lifetime.Cancel();
        grid.SetAdapter(null);
        lifetime.Dispose();
    }

    private void UpdateItems()
    {
        count.Text = $"{model.Items.Count} 部";
        sort.Label = model.Sort switch
        {
            PosterSort.Title => "片名",
            PosterSort.Year => "年份",
            PosterSort.Rating => "评分",
            _ => "最近添加"
        };
        if (empty is not null)
            viewport.RemoveView(empty);
        empty = null;
        grid.Visibility = model.Items.Count == 0 ? ViewStates.Gone : ViewStates.Visible;
        if (model.Items.Count == 0)
        {
            empty = BrowseViews.LibraryState(Context!, servers, sync, connect);
            viewport.AddView(empty, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
        }
        adapter.SetItems(model.Items);
        if (!sync.Status.IsScanning)
            refresh.Refreshing = false;
    }

    private sealed class ScrollCheck(RecyclerView recycler) : Java.Lang.Object, SwipeRefreshLayout.IOnChildScrollUpCallback
    {
        public bool CanChildScrollUp(SwipeRefreshLayout? parent, View? child) => recycler.CanScrollVertically(-1);
    }

    private sealed class PosterAdapter(BitmapLoader images, Action<long> open, CancellationToken lifetime) : RecyclerView.Adapter
    {
        private IReadOnlyList<PosterCardItem> items = [];
        private int width;
        public override int ItemCount => items.Count;

        public void SetWidth(int value)
        {
            if (width == value)
                return;
            width = value;
            NotifyDataSetChanged();
        }

        public void SetItems(IReadOnlyList<PosterCardItem> value)
        {
            if (items.SequenceEqual(value))
                return;
            items = value;
            NotifyDataSetChanged();
        }

        public override RecyclerView.ViewHolder OnCreateViewHolder(ViewGroup parent, int viewType) => new CardHolder(parent.Context!, open);

        public override void OnBindViewHolder(RecyclerView.ViewHolder holder, int position) =>
            ((CardHolder)holder).Bind(items[position], Math.Max(1, width), images, lifetime);

        public override void OnViewRecycled(Java.Lang.Object holder)
        {
            if (holder is CardHolder card)
                card.Clear();
            base.OnViewRecycled(holder);
        }
    }

    private sealed class CardHolder : RecyclerView.ViewHolder
    {
        private readonly PosterCard card;
        private long titleId;
        private CancellationTokenSource? imageRequest;

        public CardHolder(Context context, Action<long> open) : base(new FrameLayout(context))
        {
            card = new PosterCard(context);
            ((FrameLayout)ItemView).AddView(card);
            card.Click += (_, _) => open(titleId);
        }

        public void Bind(PosterCardItem item, int width, BitmapLoader images, CancellationToken lifetime)
        {
            Clear();
            imageRequest = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
            titleId = item.TitleId;
            var height = BrowseViews.PosterHeight(width);
            ItemView.LayoutParameters = new RecyclerView.LayoutParams(LayoutParams.MatchParent,
                LayoutParams.WrapContent);
            card.LayoutParameters = new FrameLayout.LayoutParams(width, LayoutParams.WrapContent, GravityFlags.Top | GravityFlags.CenterHorizontal);
            card.SetImageWidth(width);
            BrowseViews.BindPoster(card, item);
            _ = images.BindAsync(item.ImagePath, width, height, card.SetPoster, imageRequest.Token);
        }

        public void Clear()
        {
            imageRequest?.Cancel();
            imageRequest?.Dispose();
            imageRequest = null;
            card.SetPoster(null);
        }
    }
}
