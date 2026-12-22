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
    private readonly LinearLayout headingRow;
    private readonly LinearLayout tools;
    private readonly SegmentedControl sortSegments;
    private readonly PillButton scanning;
    private readonly PosterAdapter adapter;
    private readonly FrameLayout viewport;
    private View? empty;
    private readonly CancellationTokenSource lifetime = new();

    public PosterWallPage(Context context, PosterWallViewModel model, MediaKind kind, MediaServerStates servers,
        BitmapLoader images, SyncCoordinator sync, Action connect, Action<long> detail, Action<MediaKind> selectKind,
        Action showProgress)
        : base(context)
    {
        this.model = model;
        modelKind = kind;
        this.servers = servers;
        this.sync = sync;
        this.connect = connect;
        Orientation = Orientation.Vertical;

        heading = ControlHelpers.Text(context, "媒体库", TextRole.PageTitle);
        headingRow = new LinearLayout(context);
        headingRow.SetGravity(GravityFlags.CenterVertical);
        headingRow.AddView(heading);
        AddView(headingRow);

        scanning = new PillButton(context) { Label = "同步中", Tone = ButtonTone.Sort, Visibility = ViewStates.Gone };
        scanning.SetIcon(Resource.Drawable.ic_refresh);
        scanning.Click += (_, _) => showProgress();

        tools = new LinearLayout(context);
        tools.SetGravity(GravityFlags.CenterVertical);
        segments = new SegmentedControl(context);
        segments.SetOptions(["电影", "电视剧"], kind == MediaKind.Movie ? 0 : 1);
        segments.SelectionChanged += (_, index) => selectKind(index == 0 ? MediaKind.Movie : MediaKind.Tv);
        AddView(tools);

        count = new CountPill(context);
        sort = new PillButton(context) { Tone = ButtonTone.Sort };
        sort.SetIcon(Resource.Drawable.ic_down);
        sort.Click += (_, _) => ChangeSort(((int)model.Sort + 1) % SortLabels.Length);
        sortSegments = new SegmentedControl(context);
        sortSegments.SetOptions(SortLabels, (int)model.Sort);
        sortSegments.SelectionChanged += (_, index) => ChangeSort(index);

        viewport = new FrameLayout(context);
        grid = new RecyclerView(context) { VerticalScrollBarEnabled = false };
        adapter = new PosterAdapter(images, detail, lifetime.Token);
        grid.SetLayoutManager(new LinearLayoutManager(context));
        grid.SetClipToPadding(false);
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
            TopMargin = Dimens.Dp(context, Dimens.Space16)
        });
    }

    private static readonly string[] SortLabels = ["最近添加", "片名", "年份", "评分"];
    private bool? tablet;

    public void SetViewport(int width, bool isTablet, int topInset)
    {
        var context = Context!;
        var margin = Dimens.Dp(context, isTablet ? Dimens.TabletPageMargin : Dimens.PhonePageMargin);
        SetPadding(margin, topInset + Dimens.Dp(context,
            isTablet ? Dimens.TabletHeadingOffset : Dimens.PhoneLibraryHeadingOffset), margin, 0);
        grid.SetPadding(0, 0, 0, Dimens.Dp(context, isTablet ? Dimens.Space40 : Dimens.Space28));
        ((LinearLayout.LayoutParams)refresh.LayoutParameters!).TopMargin = Dimens.Dp(context,
            isTablet ? Dimens.Space18 : Dimens.Space16);

        if (tablet != isTablet)
        {
            tablet = isTablet;
            heading.Text = isTablet ? (modelKind == MediaKind.Movie ? "电影" : "电视剧") : "媒体库";
            TextStyles.Apply(heading, TextRole.PageTitle, isTablet);
            headingRow.RemoveAllViews();
            headingRow.AddView(heading);
            tools.RemoveAllViews();
            if (isTablet)
            {
                AddCount(headingRow);
                headingRow.AddView(new Space(context), new LinearLayout.LayoutParams(0, 0, 1));
                headingRow.AddView(sortSegments);
            }
            else
            {
                headingRow.AddView(new Space(context), new LinearLayout.LayoutParams(0, 0, 1));
                headingRow.AddView(scanning);
                tools.AddView(segments);
                AddCount(tools);
                tools.AddView(new Space(context), new LinearLayout.LayoutParams(0, 0, 1));
                tools.AddView(sort);
            }

            tools.Visibility = isTablet ? ViewStates.Gone : ViewStates.Visible;
            tools.SetPadding(0, Dimens.Dp(context, Dimens.Space12), 0, 0);
        }

        var available = Math.Max(1, BrowseViews.Width(context, width) - margin * 2);
        var desired = Dimens.Dp(context, isTablet ? Dimens.TabletPosterWidth : Dimens.PhonePosterWidth);
        var minGap = Dimens.Dp(context, Dimens.Space18);
        var columns = isTablet ? Math.Max(1, (available + minGap) / (desired + minGap)) : 3;
        var cardWidth = Math.Max(1, Math.Min(desired, available / columns));
        var gap = columns > 1 ? Math.Max(0, (available - cardWidth * columns) / (columns - 1)) : 0;
        adapter.SetLayout(columns, cardWidth, gap, Dimens.Dp(context, isTablet ? Dimens.Space24 : Dimens.Space18));
    }

    private void AddCount(LinearLayout row) =>
        row.AddView(count, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
        {
            LeftMargin = Dimens.Dp(Context!, Dimens.Space8)
        });

    public void SetScanning(bool active) => scanning.Visibility = active ? ViewStates.Visible : ViewStates.Gone;

    private void ChangeSort(int index)
    {
        model.Sort = (PosterSort)index;
        UpdateItems();
        if (grid!.GetAdapter()?.ItemCount > 0)
            grid.ScrollToPosition(0);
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
        sort.Label = SortLabels[(int)model.Sort];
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
        private (int Columns, int Width, int Gap, int RowGap) layout = (3, 1, 0, 0);
        public override int ItemCount => (items.Count + layout.Columns - 1) / layout.Columns;

        public void SetLayout(int columns, int width, int gap, int rowGap)
        {
            var next = (columns, width, gap, rowGap);
            if (layout == next)
                return;
            layout = next;
            NotifyDataSetChanged();
        }

        public void SetItems(IReadOnlyList<PosterCardItem> value)
        {
            if (items.SequenceEqual(value))
                return;
            items = value;
            NotifyDataSetChanged();
        }

        public override RecyclerView.ViewHolder OnCreateViewHolder(ViewGroup parent, int viewType) =>
            new RowHolder(new LinearLayout(parent.Context!) { Orientation = Orientation.Horizontal });

        public override void OnBindViewHolder(RecyclerView.ViewHolder holder, int position)
        {
            var row = (RowHolder)holder;
            row.Clear();
            row.Begin(lifetime);
            var start = position * layout.Columns;
            var end = Math.Min(start + layout.Columns, items.Count);
            ((LinearLayout)row.ItemView).SetPadding(0, 0, 0, position == ItemCount - 1 ? 0 : layout.RowGap);
            for (var index = start; index < end; index++)
                row.AddCard(items[index], layout.Width, index == start ? 0 : layout.Gap, images, open);
        }

        public override void OnViewRecycled(Java.Lang.Object holder)
        {
            if (holder is RowHolder row)
                row.Clear();
            base.OnViewRecycled(holder);
        }
    }

    private sealed class RowHolder(LinearLayout row) : RecyclerView.ViewHolder(row)
    {
        private CancellationTokenSource? imageRequest;

        public void Begin(CancellationToken lifetime)
        {
            imageRequest = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
            row.LayoutParameters = new RecyclerView.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent);
        }

        public void AddCard(PosterCardItem item, int width, int gap, BitmapLoader images, Action<long> open)
        {
            var card = new PosterCard(row.Context!);
            card.SetImageWidth(width);
            BrowseViews.BindPoster(card, item);
            card.Click += (_, _) => open(item.TitleId);
            row.AddView(card, new LinearLayout.LayoutParams(width, LayoutParams.WrapContent) { LeftMargin = gap });
            _ = images.BindAsync(item.ImagePath, width, BrowseViews.PosterHeight(width), card.SetPoster, imageRequest!.Token);
        }

        public void Clear()
        {
            imageRequest?.Cancel();
            imageRequest?.Dispose();
            imageRequest = null;
            row.RemoveAllViews();
        }
    }
}
