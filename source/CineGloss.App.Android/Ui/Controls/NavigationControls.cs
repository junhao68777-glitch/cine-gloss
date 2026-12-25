using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Theme;

namespace CineGloss.App.Android.Ui.Controls;

public sealed class NavBar : LinearLayout
{
    private readonly List<(LinearLayout Item, ImageView Icon, TextView Label)> items = [];

    public NavBar(Context context) : base(context)
    {
        Orientation = Orientation.Horizontal;
        var margin = Dimens.Dp(context, Dimens.Space6);
        SetPadding(margin, margin, margin, 0);
        var fill = new ColorDrawable(Palette.RaisedBackground);
        var line = new ColorDrawable(Palette.Divider);
        var background = new LayerDrawable([fill, line]);
        background.SetLayerHeight(1, Dimens.Dp(context, Dimens.Hairline));
        background.SetLayerGravity(1, GravityFlags.Top);
        Background = background;
        ContentDescription = "底部导航";
    }

    public event EventHandler<int>? SelectionChanged;

    public void SetItems(IReadOnlyList<(int IconResource, string Label)> entries, int selectedIndex)
    {
        RemoveAllViews();
        items.Clear();
        for (var index = 0; index < entries.Count; index++)
        {
            var itemIndex = index;
            var (iconResource, labelText) = entries[index];
            var item = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
            item.SetGravity(GravityFlags.Center);
            var icon = new ImageView(Context!);
            icon.SetImageResource(iconResource);
            var size = Dimens.Dp(Context!, Dimens.IconSize);
            item.AddView(icon, new LayoutParams(size, size));
            var label = ControlHelpers.Text(Context!, labelText, TextRole.NavLabel);
            label.Gravity = GravityFlags.Center;
            item.AddView(label, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
            {
                TopMargin = Dimens.Dp(Context!, Dimens.Space3)
            });
            item.Clickable = true;
            item.Focusable = true;
            item.Click += (_, _) => SelectionChanged?.Invoke(this, itemIndex);
            items.Add((item, icon, label));
            item.SetMinimumHeight(Dimens.Dp(Context!, Dimens.Space48));
            AddView(item, new LayoutParams(0, LayoutParams.WrapContent, 1f));
        }
        Select(selectedIndex);
    }

    public void SetBottomInset(int inset) => SetPadding(PaddingLeft, PaddingTop, PaddingRight,
        Math.Max(0, Dimens.Dp(Context!, Dimens.Space16) - inset));

    public void Select(int selectedIndex)
    {
        for (var index = 0; index < items.Count; index++)
        {
            var (item, icon, label) = items[index];
            var selected = index == selectedIndex;
            var color = selected ? Palette.White : Palette.FaintText;
            label.SetTextColor(color);
            icon.SetColorFilter(color, PorterDuff.Mode.SrcIn);
            item.ContentDescription = selected ? $"{label.Text}，已选中" : label.Text;
        }
    }
}

public sealed class TopNav : LinearLayout
{
    private readonly List<TextView> items = [];
    private readonly LinearLayout tabs;
    private readonly IconButton search;
    private readonly IconButton more;
    private readonly IconButton settings;
    private readonly IconButton back;

    public TopNav(Context context) : base(context)
    {
        Orientation = Orientation.Horizontal;
        SetGravity(GravityFlags.CenterVertical);
        back = new IconButton(context);
        back.SetIcon(Resource.Drawable.ic_back, "返回");
        back.Click += (_, _) => BackClick?.Invoke(this, EventArgs.Empty);
        var touch = Dimens.Dp(context, Dimens.IconButtonSize);
        AddView(back, new LayoutParams(touch, touch)
        {
            LeftMargin = -Dimens.Dp(context, Dimens.Space12)
        });
        AddView(ControlHelpers.Text(context, "CineGloss", TextRole.Brand),
            new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent));
        tabs = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        tabs.SetGravity(GravityFlags.CenterVertical);
        AddView(tabs, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
        {
            LeftMargin = Dimens.Dp(context, Dimens.Space18)
        });
        AddView(new View(context), new LayoutParams(0, 0, 1f));
        search = new IconButton(context);
        search.SetIcon(Resource.Drawable.ic_search, "搜索");
        search.Click += (_, _) => SearchClick?.Invoke(this, EventArgs.Empty);
        AddView(search, new LayoutParams(touch, touch));
        more = new IconButton(context) { Visibility = ViewStates.Gone };
        more.SetIcon(Resource.Drawable.ic_more, "更多");
        more.Click += (_, _) => MoreClick?.Invoke(this, EventArgs.Empty);
        AddView(more, new LayoutParams(touch, touch));
        settings = new IconButton(context);
        settings.SetIcon(Resource.Drawable.ic_gear, "设置");
        settings.Click += (_, _) => SettingsClick?.Invoke(this, EventArgs.Empty);
        AddView(settings, new LayoutParams(touch, touch));
        SetMode(true, false);
        ContentDescription = "顶部导航";
    }

    public event EventHandler<int>? SelectionChanged;
    public event EventHandler? SearchClick;
    public event EventHandler? MoreClick;
    public event EventHandler? SettingsClick;
    public event EventHandler? BackClick;

    public void SetMode(bool tablet, bool showBack)
    {
        var context = Context!;
        tabs.Visibility = tablet ? ViewStates.Visible : ViewStates.Gone;
        settings.Visibility = tablet ? ViewStates.Visible : ViewStates.Gone;
        back.Visibility = showBack ? ViewStates.Visible : ViewStates.Gone;
        SetPadding(Dimens.Dp(context, tablet ? Dimens.TabletPageMargin : Dimens.PhonePageMargin),
            PaddingTop, Dimens.Dp(context, tablet ? Dimens.Space30 : Dimens.Space10), 0);
    }

    public void SetTopInset(int inset) => SetPadding(PaddingLeft, inset, PaddingRight, 0);

    public void SetSettingsSelected(bool selected) => settings.SetSelected(selected);

    public void SetShowMore(bool visible) => more.Visibility = visible ? ViewStates.Visible : ViewStates.Gone;

    public void SetStatus(View status)
    {
        AddView(status, IndexOfChild(search), new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
        {
            LeftMargin = Dimens.Dp(Context!, Dimens.Space8)
        });
    }

    public void SetItems(IReadOnlyList<string> labels, int selectedIndex)
    {
        tabs.RemoveAllViews();
        items.Clear();
        for (var index = 0; index < labels.Count; index++)
        {
            var itemIndex = index;
            var item = ControlHelpers.Text(Context!, labels[index], TextRole.TopNavLabel);
            item.Gravity = GravityFlags.Center;
            var pad = Dimens.Dp(Context!, Dimens.Space16);
            item.SetPadding(pad, 0, pad, 0);
            item.Clickable = true;
            item.Focusable = true;
            item.Click += (_, _) => SelectionChanged?.Invoke(this, itemIndex);
            items.Add(item);
            tabs.AddView(item, new LayoutParams(LayoutParams.WrapContent, Dimens.Dp(Context!, Dimens.TopTabHeight))
            {
                LeftMargin = index == 0 ? 0 : Dimens.Dp(Context!, Dimens.Space4)
            });
        }
        Select(selectedIndex);
    }

    public void Select(int selectedIndex)
    {
        for (var index = 0; index < items.Count; index++)
        {
            var selected = index == selectedIndex;
            items[index].SetTextColor(selected ? Palette.White : Palette.SecondaryText);
            items[index].Background = ControlHelpers.Shape(Context!, selected ? Palette.FillSelected : Color.Transparent,
                Dimens.PillRadius);
            items[index].ContentDescription = selected ? $"{items[index].Text}，已选中" : items[index].Text;
        }
    }
}
