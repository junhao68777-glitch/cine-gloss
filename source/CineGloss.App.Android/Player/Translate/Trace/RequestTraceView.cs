using System.ComponentModel;
using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Translation.Tracing;
using CineGloss.Presentation.Player.Translation.Trace;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player.Translate.Trace;

internal sealed class RequestTraceView : LinearLayout
{
    private readonly RequestTraceViewModel vm;
    private readonly bool tablet;
    private bool landscape;
    private CancellationTokenSource? loadCts;

    private readonly ScrollView scroll;
    private readonly LinearLayout body;
    private readonly TextView errorText;
    private readonly LinearLayout contentHost;
    private readonly TextView headerTitle;
    private readonly TextView statusChip;
    private readonly TextView headerLine;
    private readonly HorizontalScrollView attemptScroll;
    private readonly LinearLayout attemptHost;
    private readonly LinearLayout statsGrid;
    private readonly SegmentedControl tabSwitch;
    private readonly TextView tabHint;
    private readonly TraceProcessTab processTab;
    private readonly TraceCompareTab compareTab;
    private readonly TraceRawTab rawTab;
    private bool syncingTab;

    public bool IsOpen => Visibility == ViewStates.Visible;
    public event Action? Closed;
    public event Action<string>? ToastRequested;

    public RequestTraceView(Context context, IRequestTraceStore store, bool tablet) : base(context)
    {
        this.tablet = tablet;
        vm = new RequestTraceViewModel(store);
        vm.PropertyChanged += OnViewModelChanged;

        Orientation = Orientation.Vertical;
        SetBackgroundColor(Palette.Background);
        Clickable = true;
        Focusable = true;
        Visibility = ViewStates.Gone;

        // Fixed top bar
        var topBar = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        topBar.SetGravity(GravityFlags.CenterVertical);
        topBar.SetPadding(Dp(tablet ? 24 : 8), Dp(6), Dp(12), Dp(6));
        var backBtn = new PlaybackIconButton(context, 48, 22);
        backBtn.SetIcon(Resource.Drawable.ic_back, "返回");
        backBtn.Click += (_, _) => Close();
        topBar.AddView(backBtn);
        var pageTitle = ControlHelpers.Text(context, "请求与回复", TextRole.SectionTitle);
        TextStyles.ApplyFont(pageTitle, 17, 700);
        pageTitle.SetTextColor(Palette.White);
        topBar.AddView(pageTitle, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(6) });
        AddView(topBar, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        var divider = new View(context);
        divider.SetBackgroundColor(Palette.Divider);
        AddView(divider, new LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(Dimens.Hairline)));

        scroll = new ScrollView(context) { VerticalScrollBarEnabled = false };
        body = new LinearLayout(context) { Orientation = Orientation.Vertical };
        ApplyBodyPadding();

        errorText = ControlHelpers.Text(context, string.Empty, TextRole.Body);
        errorText.SetTextColor(Palette.SecondaryText);
        errorText.Gravity = GravityFlags.Center;
        errorText.SetPadding(Dp(20), Dp(48), Dp(20), Dp(48));
        errorText.Visibility = ViewStates.Gone;
        body.AddView(errorText);

        contentHost = new LinearLayout(context) { Orientation = Orientation.Vertical };

        // Header title + status chip
        var titleRow = new WrappingRow(context, 8);
        headerTitle = ControlHelpers.Text(context, string.Empty, TextRole.SectionTitle);
        TextStyles.ApplyFont(headerTitle, 18, 700);
        headerTitle.SetTextColor(Palette.White);
        titleRow.AddView(headerTitle);
        statusChip = new TextView(context);
        TextStyles.ApplyFont(statusChip, 11.5f, 700);
        statusChip.SetPadding(Dp(8), Dp(3), Dp(8), Dp(3));
        titleRow.AddView(statusChip);
        contentHost.AddView(titleRow);

        headerLine = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
        TextStyles.ApplyFont(headerLine, 12, 400);
        headerLine.SetTextColor(Palette.SecondaryText);
        contentHost.AddView(headerLine, MarginTop(4));

        // Attempt switcher
        attemptScroll = new HorizontalScrollView(context) { HorizontalScrollBarEnabled = false, Visibility = ViewStates.Gone };
        attemptHost = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        attemptHost.Background = ControlHelpers.Shape(context, Palette.Fill, 999);
        attemptHost.SetPadding(Dp(3), Dp(3), Dp(3), Dp(3));
        attemptScroll.AddView(attemptHost);
        contentHost.AddView(attemptScroll, MarginTop(12));

        // 6 stats grid
        statsGrid = new LinearLayout(context) { Orientation = Orientation.Vertical };
        contentHost.AddView(statsGrid, MarginTop(12));

        // 3 tabs
        tabSwitch = new SegmentedControl(context);
        tabSwitch.SetOptions(["过程", "原文与译文", "原始数据"], 0, fillWidth: true);
        tabSwitch.SelectionChanged += (_, idx) =>
        {
            if (syncingTab)
                return;
            vm.Tab = idx switch
            {
                1 => TraceTab.Compare,
                2 => TraceTab.Raw,
                _ => TraceTab.Process
            };
        };
        contentHost.AddView(tabSwitch, MarginTop(14));

        tabHint = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
        TextStyles.ApplyFont(tabHint, 11.5f, 400);
        contentHost.AddView(tabHint, MarginTop(6));

        processTab = new TraceProcessTab(context, key => vm.SelectPart(key));
        contentHost.AddView(processTab, MarginTop(12));

        compareTab = new TraceCompareTab(
            context,
            key => vm.OpenPart = key,
            filter => vm.Filter = filter,
            () => vm.BeforeOpen = !vm.BeforeOpen,
            () => vm.AfterOpen = !vm.AfterOpen,
            () => vm.ShowAll());
        compareTab.Visibility = ViewStates.Gone;
        contentHost.AddView(compareTab, MarginTop(12));

        rawTab = new TraceRawTab(
            context,
            expand => vm.ExpandUser = expand,
            stream => vm.ShowStream = stream,
            () => CopyToClipboard(vm.CopyRequest()),
            () => CopyToClipboard(vm.CopyResponse()));
        rawTab.Visibility = ViewStates.Gone;
        contentHost.AddView(rawTab, MarginTop(12));

        // Footer shield note (no file path on Android, per prototype)
        var footer = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        footer.SetGravity(GravityFlags.CenterVertical);
        footer.Background = ControlHelpers.Shape(context, Palette.Fill, 12);
        footer.SetPadding(Dp(12), Dp(10), Dp(12), Dp(10));
        var shield = new ImageView(context) { ImportantForAccessibility = ImportantForAccessibility.No };
        shield.SetImageResource(Resource.Drawable.ic_shield);
        shield.SetColorFilter(Palette.FaintText);
        footer.AddView(shield, new LayoutParams(Dp(18), Dp(18)) { RightMargin = Dp(8) });
        var footerText = ControlHelpers.Text(context, "记录只存在本机，不含 API Key；删除这一集的译文时一起删除。", TextRole.FaintCaption);
        TextStyles.ApplyFont(footerText, 11.5f, 400);
        footer.AddView(footerText, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        contentHost.AddView(footer, MarginTop(18));

        body.AddView(contentHost);
        scroll.AddView(body, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        AddView(scroll, new LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1f));
    }

    public async Task OpenAsync(TraceTarget target)
    {
        CancelLoad();
        compareTab.ResetSpoiler();
        Visibility = ViewStates.Visible;
        BringToFront();
        scroll.ScrollTo(0, 0);

        var cts = new CancellationTokenSource();
        loadCts = cts;
        try
        {
            await vm.LoadAsync(target, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (cts.IsCancellationRequested || !IsOpen)
            return;

        RenderAll();
    }

    public bool Close()
    {
        if (!IsOpen)
            return false;
        CancelLoad();
        Visibility = ViewStates.Gone;
        Closed?.Invoke();
        return true;
    }

    public void SetLandscape(bool value)
    {
        if (landscape == value)
            return;
        landscape = value;
        ApplyBodyPadding();
        processTab.SetSideBySide(tablet && landscape);
        compareTab.SetWideParts(tablet || landscape);
        rawTab.SetSideBySide(tablet && landscape);
        if (IsOpen && string.IsNullOrEmpty(vm.LoadError))
        {
            RenderStats();
            compareTab.BindPartsAndBody(vm);
        }
    }

    public void Release()
    {
        CancelLoad();
        vm.PropertyChanged -= OnViewModelChanged;
    }

    private void CancelLoad()
    {
        loadCts?.Cancel();
        loadCts?.Dispose();
        loadCts = null;
    }

    private void ApplyBodyPadding()
    {
        var padH = Dp(tablet ? 36 : (landscape ? 24 : 18));
        body.SetPadding(padH, Dp(8), padH, Dp(24));
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!IsOpen)
            return;
        Post(() =>
        {
            if (!IsOpen)
                return;
            switch (e.PropertyName)
            {
                case nameof(RequestTraceViewModel.Tab):
                case nameof(RequestTraceViewModel.TabHint):
                    RenderTabs();
                    UpdateActiveTabVisibility();
                    break;
                case nameof(RequestTraceViewModel.SelectedAttempt):
                    compareTab.ResetSpoiler();
                    RenderAll();
                    break;
                case nameof(RequestTraceViewModel.OpenPart):
                    compareTab.BindPartsAndBody(vm);
                    break;
                case nameof(RequestTraceViewModel.BeforeOpen):
                case nameof(RequestTraceViewModel.AfterOpen):
                case nameof(RequestTraceViewModel.VisibleRows):
                case nameof(RequestTraceViewModel.HiddenCount):
                case nameof(RequestTraceViewModel.Filter):
                    compareTab.BindCues(vm);
                    break;
                case nameof(RequestTraceViewModel.RequestLines):
                case nameof(RequestTraceViewModel.RequestSize):
                case nameof(RequestTraceViewModel.ExpandUser):
                    rawTab.BindRequest(vm);
                    break;
                case nameof(RequestTraceViewModel.ResponseLines):
                case nameof(RequestTraceViewModel.ResponseLabel):
                case nameof(RequestTraceViewModel.ShowStream):
                    rawTab.BindResponse(vm);
                    break;
            }
        });
    }

    private void RenderAll()
    {
        var hasError = !string.IsNullOrEmpty(vm.LoadError);
        errorText.Visibility = hasError ? ViewStates.Visible : ViewStates.Gone;
        errorText.Text = vm.LoadError ?? string.Empty;
        contentHost.Visibility = hasError ? ViewStates.Gone : ViewStates.Visible;
        if (hasError)
            return;

        processTab.SetSideBySide(tablet && landscape);
        compareTab.SetWideParts(tablet || landscape);
        rawTab.SetSideBySide(tablet && landscape);

        headerTitle.Text = vm.HeaderTitle;
        headerLine.Text = vm.HeaderLine;
        statusChip.Visibility = string.IsNullOrEmpty(vm.StatusText) ? ViewStates.Gone : ViewStates.Visible;
        statusChip.Text = vm.StatusText;
        var (fg, bg) = TraceProcessTab.StateColors(vm.StatusStyle);
        statusChip.SetTextColor(fg);
        statusChip.Background = ControlHelpers.Shape(Context!, bg, 999);

        RenderAttempts();
        RenderStats();
        RenderTabs();
        processTab.Bind(vm);
        compareTab.Bind(vm);
        rawTab.BindRequest(vm);
        rawTab.BindResponse(vm);
        UpdateActiveTabVisibility();
    }

    private void RenderAttempts()
    {
        attemptHost.RemoveAllViews();
        attemptScroll.Visibility = vm.Attempts.Count > 1 ? ViewStates.Visible : ViewStates.Gone;
        if (vm.Attempts.Count <= 1)
            return;

        for (var i = 0; i < vm.Attempts.Count; i++)
        {
            var idx = i;
            var item = vm.Attempts[i];
            var selected = idx == vm.SelectedAttempt;

            var pill = new LinearLayout(Context!)
            {
                Orientation = Orientation.Horizontal,
                Clickable = true,
                Focusable = true
            };
            pill.SetGravity(GravityFlags.CenterVertical);
            pill.SetPadding(Dp(12), Dp(6), Dp(12), Dp(6));
            if (selected)
                pill.Background = ControlHelpers.Shape(Context!, Palette.FillSelected, 999);

            var dotColor = item.DotStyle switch
            {
                "ok" => Palette.Success,
                "warn" => Palette.Warning,
                _ => Palette.Danger
            };
            var dot = new View(Context!) { Background = ControlHelpers.Shape(Context!, dotColor, 999) };
            pill.AddView(dot, new LayoutParams(Dp(7), Dp(7)) { RightMargin = Dp(6) });

            var lbl = new TextView(Context!) { Text = item.Label };
            TextStyles.ApplyFont(lbl, 12.5f, 600);
            lbl.SetTextColor(selected ? Palette.White : Palette.SecondaryText);
            pill.AddView(lbl);

            if (!string.IsNullOrEmpty(item.Summary))
            {
                var summary = new TextView(Context!) { Text = item.Summary };
                TextStyles.ApplyFont(summary, 11.5f, 400);
                summary.SetTextColor(Palette.FaintText);
                pill.AddView(summary, new LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { LeftMargin = Dp(6) });
            }

            pill.Click += (_, _) => vm.SelectedAttempt = idx;
            attemptHost.AddView(pill);
        }
    }

    private void RenderStats()
    {
        statsGrid.RemoveAllViews();
        var cols = landscape ? 6 : (tablet ? 3 : 2);
        var gap = Dp(8);
        LinearLayout? rowLayout = null;
        for (var i = 0; i < vm.Stats.Count; i++)
        {
            if (i % cols == 0)
            {
                rowLayout = new LinearLayout(Context!) { Orientation = Orientation.Horizontal };
                statsGrid.AddView(rowLayout, MarginTop(i > 0 ? 8 : 0));
            }
            var stat = vm.Stats[i];
            var tile = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
            tile.Background = ControlHelpers.Shape(Context!, Palette.Fill, 12);
            tile.SetPadding(Dp(12), Dp(10), Dp(12), Dp(10));

            var lbl = ControlHelpers.Text(Context!, stat.Label, TextRole.FaintCaption);
            TextStyles.ApplyFont(lbl, 11, 600);
            tile.AddView(lbl);

            var val = new TextView(Context!) { Text = stat.Value };
            TextStyles.ApplyFont(val, 15, 700);
            val.SetTextColor(Palette.White);
            val.SetSingleLine(true);
            val.Ellipsize = global::Android.Text.TextUtils.TruncateAt.End;
            tile.AddView(val, MarginTop(2));

            var note = ControlHelpers.Text(Context!, stat.Note, TextRole.FaintCaption);
            TextStyles.ApplyFont(note, 10.5f, 400);
            note.SetSingleLine(true);
            note.Ellipsize = global::Android.Text.TextUtils.TruncateAt.End;
            tile.AddView(note, MarginTop(1));

            rowLayout!.AddView(tile, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
            {
                LeftMargin = i % cols > 0 ? gap : 0
            });
        }
        var rem = vm.Stats.Count % cols;
        if (rem != 0 && rowLayout is not null)
        {
            for (var p = rem; p < cols; p++)
                rowLayout.AddView(new View(Context!), new LayoutParams(0, 1, 1f) { LeftMargin = gap });
        }
    }

    private void RenderTabs()
    {
        syncingTab = true;
        try
        {
            tabSwitch.SetOptions(["过程", vm.CompareTabLabel, "原始数据"], vm.Tab switch
            {
                TraceTab.Compare => 1,
                TraceTab.Raw => 2,
                _ => 0
            }, fillWidth: true);
        }
        finally { syncingTab = false; }

        tabHint.Text = vm.TabHint;
        tabHint.Visibility = string.IsNullOrEmpty(vm.TabHint) ? ViewStates.Gone : ViewStates.Visible;
    }

    private void UpdateActiveTabVisibility()
    {
        processTab.Visibility = vm.Tab == TraceTab.Process ? ViewStates.Visible : ViewStates.Gone;
        compareTab.Visibility = vm.Tab == TraceTab.Compare ? ViewStates.Visible : ViewStates.Gone;
        rawTab.Visibility = vm.Tab == TraceTab.Raw ? ViewStates.Visible : ViewStates.Gone;
    }

    private void CopyToClipboard(string text)
    {
        try
        {
            if (Context!.GetSystemService(Context.ClipboardService) is not ClipboardManager clipboard)
            {
                ToastRequested?.Invoke("复制失败，内容太长");
                return;
            }
            var clip = ClipData.NewPlainText("CineGloss", text);
            clipboard.PrimaryClip = clip;
            ToastRequested?.Invoke("已复制");
        }
        catch
        {
            ToastRequested?.Invoke("复制失败，内容太长");
        }
    }

    private LayoutParams MarginTop(float dp) => new(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
    {
        TopMargin = dp > 0 ? Dp(dp) : 0
    };

    private int Dp(float value) => Dimens.Dp(Context!, value);
}
