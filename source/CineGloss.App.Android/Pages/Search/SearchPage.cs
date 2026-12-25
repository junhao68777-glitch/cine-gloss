using System.Globalization;
using Android.Content;
using Android.Text;
using Android.Views;
using Android.Views.InputMethods;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Images;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Navigation;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Pages.Search;

/// <summary>Full page on phones, floating panel on tablets.</summary>
internal sealed class SearchPage : FrameLayout, IOverlayPage
{
    private readonly SearchViewModel model;
    private readonly BitmapLoader images;
    private readonly Action<long> open;
    private readonly Action close;
    private readonly MaxHeightPanel panel;
    private readonly LinearLayout bar;
    private readonly IconButton back;
    private readonly LinearLayout field;
    private readonly EditText input;
    private readonly ScrollView scroll;
    private readonly LinearLayout list;
    private readonly ScrollTracker tracker = new();
    private IReadOnlyList<SearchResultItem> shown = [];
    private CancellationTokenSource imageRequests = new();
    private bool tablet;
    private bool closed;

    public SearchPage(Context context, SearchViewModel model, BitmapLoader images, Action<long> open, Action close) : base(context)
    {
        this.model = model;
        this.images = images;
        this.open = open;
        this.close = close;
        Clickable = true;
        Click += (_, _) =>
        {
            if (tablet)
                Back();
        };

        panel = new MaxHeightPanel(context) { Orientation = Orientation.Vertical, Clickable = true };
        bar = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        bar.SetGravity(GravityFlags.CenterVertical);
        back = new IconButton(context);
        back.SetIcon(Resource.Drawable.ic_back, "返回");
        back.Click += (_, _) => Back();
        bar.AddView(back);

        field = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        field.SetGravity(GravityFlags.CenterVertical);
        field.SetPadding(Dp(16), 0, Dp(16), 0);
        field.Background = ControlHelpers.Shape(context, Palette.FillSecondary, Dimens.PillRadius);
        var icon = new ImageView(context);
        icon.SetImageResource(Resource.Drawable.ic_search);
        icon.SetColorFilter(Palette.FaintText);
        field.AddView(icon, new LinearLayout.LayoutParams(Dp(20), Dp(20)) { RightMargin = Dp(10) });
        input = new EditText(context) { Hint = "搜索片名或文件名", Background = null };
        input.SetSingleLine(true);
        TextStyles.Apply(input, TextRole.Input);
        input.SetHintTextColor(Palette.FaintText);
        input.SetPadding(0, 0, 0, 0);
        input.ImeOptions = ImeAction.Search;
        input.TextChanged += (_, _) =>
        {
            model.Query = input.Text ?? string.Empty;
            tracker.Position = null;
            Render();
        };
        input.EditorAction += (_, args) =>
        {
            HideKeyboard();
            args.Handled = true;
        };
        field.AddView(input, new LinearLayout.LayoutParams(0, LayoutParams.MatchParent, 1f));
        bar.AddView(field);
        panel.AddView(bar, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));

        list = new LinearLayout(context) { Orientation = Orientation.Vertical };
        scroll = new ScrollView(context) { VerticalScrollBarEnabled = false };
        scroll.AddView(list);
        scroll.ScrollChange += (_, args) =>
        {
            if (args.ScrollY != args.OldScrollY)
                HideKeyboard();
        };
        tracker.Attach(scroll);
        panel.AddView(scroll);
        AddView(panel);
        LayoutFor(false, 0);
    }

    public string Query => input.Text ?? string.Empty;

    public ScrollAnchor? Position => tracker.Position;

    public void Start(string? query, bool showKeyboard, ScrollAnchor? position = null)
    {
        input.Text = query ?? string.Empty;
        input.SetSelection(Query.Length);
        model.Query = Query;
        Render();
        tracker.Position = position;
        tracker.Restore();
        if (!showKeyboard)
            return;
        input.Post(() =>
        {
            if (closed)
                return;
            input.RequestFocus();
            if (Context?.GetSystemService(Context.InputMethodService) is InputMethodManager imm)
                imm.ShowSoftInput(input, ShowFlags.Implicit);
        });
    }

    /// <summary>Runs the same query again after the library changed.</summary>
    public void Refresh()
    {
        model.Refresh();
        Render();
    }

    public void LayoutFor(bool isTablet, int availableHeight)
    {
        tablet = isTablet;
        var context = Context!;
        back.Visibility = isTablet ? ViewStates.Gone : ViewStates.Visible;
        var fieldHeight = Dp(isTablet ? 56 : 48);
        field.LayoutParameters = new LinearLayout.LayoutParams(0, fieldHeight, 1f)
        {
            LeftMargin = isTablet ? 0 : Dp(6)
        };
        TextStyles.ApplyFont(input, isTablet ? 18 : 16, 400);
        if (isTablet)
        {
            bar.SetPadding(Dp(14), 0, Dp(14), Dp(8));
            var background = ControlHelpers.Shape(context, Palette.Frosted, 22);
            background.SetStroke(Dp(Dimens.Hairline), Palette.FrostedBorder);
            panel.Background = background;
            panel.ClipToOutline = true;
            panel.SetPadding(0, Dp(14), 0, Dp(10));
            // The design puts the panel 90 dp below the top of the screen; the status bar is already padded out.
            var statusBar = RootWindowInsets?.GetInsets(WindowInsets.Type.SystemBars()).Top ?? 0;
            var top = Math.Max(0, Dp(90) - statusBar);
            panel.MaxHeight = Math.Max(Dp(160), availableHeight - top - Dp(20));
            var width = Math.Min(Dp(640), (context.Resources?.DisplayMetrics?.WidthPixels ?? int.MaxValue) - Dp(40));
            panel.LayoutParameters = new LayoutParams(width, LayoutParams.WrapContent,
                GravityFlags.Top | GravityFlags.CenterHorizontal) { TopMargin = top };
            scroll.LayoutParameters = new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent);
        }
        else
        {
            bar.SetPadding(Dp(8), Dp(Dimens.PhoneLibraryHeadingOffset), Dp(16), Dp(10));
            panel.Background = null;
            panel.ClipToOutline = false;
            panel.SetPadding(0, 0, 0, 0);
            panel.MaxHeight = null;
            panel.LayoutParameters = new LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent);
            scroll.LayoutParameters = new LinearLayout.LayoutParams(LayoutParams.MatchParent, 0, 1f);
        }
    }

    public void Back()
    {
        Close();
        close();
    }

    public void Close()
    {
        if (closed)
            return;
        closed = true;
        HideKeyboard();
        imageRequests.Cancel();
        imageRequests.Dispose();
    }

    private void Render()
    {
        if (closed)
            return;
        var results = model.Results;
        if (results.Count > 0 && shown.SequenceEqual(results))
            return;
        shown = results;
        imageRequests.Cancel();
        imageRequests.Dispose();
        imageRequests = new CancellationTokenSource();
        tracker.Clear();
        list.RemoveAllViews();
        scroll.ScrollTo(0, 0);
        if (results.Count == 0)
        {
            tracker.Restore();
            if (model.StatusText.Length == 0)
                return;
            var status = ControlHelpers.Text(Context!, model.StatusText, TextRole.Body);
            status.SetTextColor(Palette.SecondaryText);
            status.Gravity = GravityFlags.CenterHorizontal;
            status.SetPadding(Dp(20), Dp(40), Dp(20), Dp(40));
            list.AddView(status, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
            return;
        }
        foreach (var item in results)
        {
            var row = CreateRow(item);
            tracker.Add(item.TitleId.ToString(CultureInfo.InvariantCulture), row);
            list.AddView(row, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
        }
        tracker.Restore();
    }

    private View CreateRow(SearchResultItem item)
    {
        var context = Context!;
        var row = new LinearLayout(context) { Orientation = Orientation.Horizontal, Clickable = true, Focusable = true };
        row.SetGravity(GravityFlags.CenterVertical);
        row.SetPadding(Dp(20), Dp(8), Dp(20), Dp(8));
        row.ContentDescription = string.Join("，",
            new[] { item.Title, item.OriginalTitle, item.Detail }.Where(text => !string.IsNullOrEmpty(text)));
        ControlHelpers.AddPressFeedback(row);

        var poster = new ImageView(context)
        {
            Background = ControlHelpers.Shape(context, Palette.FillSecondary, 6),
            ClipToOutline = true
        };
        poster.SetScaleType(ImageView.ScaleType.CenterCrop);
        row.AddView(poster, new LinearLayout.LayoutParams(Dp(44), Dp(66)) { RightMargin = Dp(14) });

        var copy = new LinearLayout(context) { Orientation = Orientation.Vertical };
        var title = ControlHelpers.Text(context, item.Title, TextRole.BodyStrong);
        TextStyles.ApplyFont(title, 15, 700);
        copy.AddView(title);
        if (item.OriginalTitle is { } original)
            copy.AddView(ControlHelpers.Text(context, original, TextRole.FaintCaption));
        copy.AddView(ControlHelpers.Text(context, item.Detail, TextRole.FaintCaption));
        row.AddView(copy, new LinearLayout.LayoutParams(0, LayoutParams.WrapContent, 1f));

        row.Click += (_, _) => open(item.TitleId);
        _ = images.BindAsync(item.ImagePath, Dp(44), Dp(66), poster.SetImageDrawable, imageRequests.Token);
        return row;
    }

    private void HideKeyboard()
    {
        if (WindowToken is { } token && Context?.GetSystemService(Context.InputMethodService) is InputMethodManager imm)
            imm.HideSoftInputFromWindow(token, HideSoftInputFlags.None);
    }

    private int Dp(float value) => Dimens.Dp(Context!, value);
}
