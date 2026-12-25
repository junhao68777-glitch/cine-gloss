using System.Globalization;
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
using CineGloss.Presentation.Navigation;
using CineGloss.Presentation.Shell;

namespace CineGloss.App.Android.Pages.Library;

internal sealed class PosterWallPage : LinearLayout, IBrowserPage
{
    private readonly PosterWallViewModel model;
    private readonly MediaKind modelKind;
    private readonly MediaServerStates servers;
    private readonly SyncCoordinator sync;
    private readonly Action connect;
    private readonly Action addFolder;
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
    private readonly TranslationTasksBadge tasksBadge;
    private readonly IconButton searchButton;
    private readonly PosterAdapter adapter;
    private readonly FrameLayout viewport;
    private View? empty;
    private ScrollAnchor? position;
    private readonly CancellationTokenSource lifetime = new();

    public PosterWallPage(Context context, PosterWallViewModel model, MediaKind kind, MediaServerStates servers,
        BitmapLoader images, SyncCoordinator sync, Action connect, Action addFolder, Action<long> detail,
        Action<MediaKind> selectKind, Action showProgress, Action showTasks, Action search)
        : base(context)
    {
        this.model = model;
        modelKind = kind;
        this.servers = servers;
        this.sync = sync;
        this.connect = connect;
        this.addFolder = addFolder;
        Orientation = Orientation.Vertical;

        heading = ControlHelpers.Text(context, "媒体库", TextRole.PageTitle);
        headingRow = new LinearLayout(context);
        headingRow.SetGravity(GravityFlags.CenterVertical);
        headingRow.AddView(heading);
        AddView(headingRow);

        scanning = new PillButton(context) { Label = "同步中", Tone = ButtonTone.Sort, Visibility = ViewStates.Gone };
        scanning.SetIcon(Resource.Drawable.ic_refresh);
        scanning.Click += (_, _) => showProgress();
        tasksBadge = new TranslationTasksBadge(context);
        tasksBadge.Click += (_, _) => showTasks();
        searchButton = new IconButton(context);
        searchButton.SetIcon(Resource.Drawable.ic_search, "搜索");
        searchButton.Click += (_, _) => search();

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
        grid.AddOnScrollListener(new ScrollRecorder(RecordPosition));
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

    // Only the grid scrolls, so a banner above the heading stays put.
    public int ScrollOffset => 0;
    public event EventHandler? Scrolled { add { } remove { } }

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
                headingRow.AddView(tasksBadge, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
                {
                    LeftMargin = Dimens.Dp(context, Dimens.Space8)
                });
                var touch = Dimens.Dp(context, Dimens.IconButtonSize);
                headingRow.AddView(searchButton, new LinearLayout.LayoutParams(touch, touch)
                {
                    // The icon button reaches closer to the screen edge than the page margin.
                    RightMargin = -Dimens.Dp(context, Dimens.Space10)
                });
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
        if (adapter.SetLayout(columns, cardWidth, gap, Dimens.Dp(context, isTablet ? Dimens.Space24 : Dimens.Space18)))
            ApplyPosition();
    }

    public PageState Capture() => new() { Position = position, Sort = model.Sort };

    public void Restore(PageState state)
    {
        position = state.Position;
        if (state.Sort is not { } order)
            return;
        model.Sort = order;
        sortSegments.SetOptions(SortLabels, (int)order);
    }

    // The anchor is the first card of the top row, so it survives a change of column count.
    private void RecordPosition()
    {
        var rows = (LinearLayoutManager)grid.GetLayoutManager()!;
        var row = rows.FindFirstVisibleItemPosition();
        if (row < 0 || rows.FindViewByPosition(row) is not { } view)
            return;
        if (view.Top + view.Height / 2 <= 0 && rows.FindViewByPosition(row + 1) is { } below)
            (row, view) = (row + 1, below);
        var index = row * adapter.Columns;
        position = index >= model.Items.Count || (row == 0 && view.Top >= 0) ? null
            : new ScrollAnchor(Key(model.Items[index]), index, view.Top);
    }

    private void ApplyPosition()
    {
        if (position is not { } anchor)
            return;
        var index = ScrollAnchor.Find(model.Items.Select(Key).ToArray(), anchor);
        if (index < 0)
            return;
        var half = BrowseViews.PosterHeight(adapter.CardWidth) / 2;
        ((LinearLayoutManager)grid.GetLayoutManager()!).ScrollToPositionWithOffset(
            index / adapter.Columns, Math.Max(-half, anchor.Offset));
    }

    private static string Key(PosterCardItem item) => item.TitleId.ToString(CultureInfo.InvariantCulture);

    private void AddCount(LinearLayout row) =>
        row.AddView(count, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
        {
            LeftMargin = Dimens.Dp(Context!, Dimens.Space8)
        });

    public void SetScanning(bool active, bool iconOnly)
    {
        scanning.Visibility = active ? ViewStates.Visible : ViewStates.Gone;
        scanning.SetIconOnly(iconOnly);
    }

    public void SetTasks(TranslationTasksViewModel vm, bool show)
    {
        tasksBadge.Bind(vm);
        if (!show)
            tasksBadge.Visibility = ViewStates.Gone;
    }

    private void ChangeSort(int index)
    {
        model.Sort = (PosterSort)index;
        position = null;
        UpdateItems();
        if (grid!.GetAdapter()?.ItemCount > 0)
            grid.ScrollToPosition(0);
    }

    public void Reload()
    {
        model.Reload();
        UpdateItems();
    }

    public void RefreshStatus()
    {
        model.Reload();
        if (model.Items.Count == 0 || !adapter.UpdateBadges(model.Items))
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
            empty = BrowseViews.LibraryState(Context!, servers, sync, connect, addFolder);
            viewport.AddView(empty, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
        }
        adapter.SetItems(model.Items);
        ApplyPosition();
        if (!sync.Status.IsScanning)
            refresh.Refreshing = false;
    }

    // A layout pass reports a scroll of zero; only real movement is the user's.
    private sealed class ScrollRecorder(Action record) : RecyclerView.OnScrollListener
    {
        public override void OnScrolled(RecyclerView recyclerView, int dx, int dy)
        {
            if (dy != 0)
                record();
        }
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

        public int Columns => layout.Columns;
        public int CardWidth => layout.Width;

        public bool SetLayout(int columns, int width, int gap, int rowGap)
        {
            var next = (columns, width, gap, rowGap);
            if (layout == next)
                return false;
            layout = next;
            NotifyDataSetChanged();
            return true;
        }

        public void SetItems(IReadOnlyList<PosterCardItem> value)
        {
            if (items.SequenceEqual(value))
                return;
            items = value;
            NotifyDataSetChanged();
        }

        public bool UpdateBadges(IReadOnlyList<PosterCardItem> next)
        {
            if (items.Count != next.Count)
                return false;
            for (var i = 0; i < items.Count; i++)
            {
                if (items[i].TitleId != next[i].TitleId)
                    return false;
            }
            var changedRows = new HashSet<int>();
            for (var i = 0; i < items.Count; i++)
            {
                if (items[i].Status != next[i].Status)
                    changedRows.Add(i / layout.Columns);
            }
            items = next;
            foreach (var row in changedRows)
                NotifyItemChanged(row, BadgePayload);
            return true;
        }

        private static readonly Java.Lang.String BadgePayload = new("badge");

        public override void OnBindViewHolder(RecyclerView.ViewHolder holder, int position, IList<Java.Lang.Object> payloads)
        {
            if (payloads.Count > 0 && holder is RowHolder row)
            {
                var start = position * layout.Columns;
                var end = Math.Min(start + layout.Columns, items.Count);
                row.UpdateBadges(items, start, end);
                return;
            }
            base.OnBindViewHolder(holder, position, payloads);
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

        public void UpdateBadges(IReadOnlyList<PosterCardItem> items, int start, int end)
        {
            for (var i = 0; i < row.ChildCount && start + i < end; i++)
            {
                if (row.GetChildAt(i) is PosterCard card)
                    card.SetBadge(items[start + i].Status);
            }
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
