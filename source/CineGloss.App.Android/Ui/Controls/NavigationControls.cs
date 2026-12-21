using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Theme;

namespace CineGloss.App.Android.Ui.Controls;

public sealed class NavBar : LinearLayout
{
    private readonly List<LinearLayout> items = [];
    private readonly List<TextView> labels = [];

    public NavBar(Context context) : base(context)
    {
        Orientation = Orientation.Horizontal;
        SetBackgroundColor(Palette.RaisedBackground);
        ContentDescription = "底部导航";
    }

    public event EventHandler<int>? SelectionChanged;

    public void SetItems(IReadOnlyList<(int IconResource, string Label)> entries, int selectedIndex)
    {
        RemoveAllViews();
        items.Clear();
        labels.Clear();
        for (var index = 0; index < entries.Count; index++)
        {
            var itemIndex = index;
            var (iconResource, labelText) = entries[index];
            var item = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
            item.SetGravity(GravityFlags.Center);
            var icon = new ImageView(Context!);
            icon.SetScaleType(ImageView.ScaleType.CenterInside);
            icon.SetImageResource(iconResource);
            var iconSize = Dimens.Dp(Context!, Dimens.Space24);
            item.AddView(icon, new LinearLayout.LayoutParams(iconSize, iconSize));
            var label = ControlHelpers.Text(Context!, labelText, TextRole.Caption);
            label.Gravity = GravityFlags.Center;
            item.AddView(label, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent));
            item.ContentDescription = labelText;
            item.Clickable = true;
            item.Focusable = true;
            item.Click += (_, _) => SelectionChanged?.Invoke(this, itemIndex);
            items.Add(item);
            labels.Add(label);
            AddView(item, new LinearLayout.LayoutParams(0, Dimens.Dp(Context!, Dimens.Space56), 1f));
        }
        Select(selectedIndex);
    }

    public void Select(int selectedIndex)
    {
        for (var index = 0; index < items.Count; index++)
        {
            var selected = index == selectedIndex;
            labels[index].SetTextColor(selected ? Palette.Text : Palette.FaintText);
            items[index].SetBackground(ControlHelpers.Shape(Context!, selected ? Palette.FillSelected : Color.Transparent,
                Dimens.PillRadius));
            items[index].ContentDescription = selected ? $"{labels[index].Text}，已选中" : labels[index].Text;
        }
    }
}

public sealed class TopNav : LinearLayout
{
    private readonly List<TextView> items = [];

    public TopNav(Context context) : base(context)
    {
        Orientation = Orientation.Horizontal;
        SetGravity(GravityFlags.CenterVertical);
        SetMinimumHeight(Dimens.Dp(context, Dimens.Space56));
        SetPadding(Dimens.Dp(context, Dimens.Space16), 0, Dimens.Dp(context, Dimens.Space16), 0);
        SetBackgroundColor(Palette.RaisedBackground);
        ContentDescription = "顶部导航";
    }

    public event EventHandler<int>? SelectionChanged;

    public void SetItems(IReadOnlyList<string> labels, int selectedIndex)
    {
        RemoveAllViews();
        items.Clear();
        for (var index = 0; index < labels.Count; index++)
        {
            var itemIndex = index;
            var item = ControlHelpers.Text(Context!, labels[index], TextRole.Button);
            item.Gravity = GravityFlags.Center;
            item.SetPadding(Dimens.Dp(Context!, Dimens.Space16), Dimens.Dp(Context!, Dimens.Space8),
                Dimens.Dp(Context!, Dimens.Space16), Dimens.Dp(Context!, Dimens.Space8));
            item.Clickable = true;
            item.Focusable = true;
            item.Click += (_, _) => SelectionChanged?.Invoke(this, itemIndex);
            items.Add(item);
            AddView(item, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.MatchParent));
        }
        Select(selectedIndex);
    }

    public void Select(int selectedIndex)
    {
        for (var index = 0; index < items.Count; index++)
        {
            var selected = index == selectedIndex;
            items[index].SetTextColor(selected ? Palette.Text : Palette.SecondaryText);
            items[index].SetBackground(ControlHelpers.Shape(Context!, selected ? Palette.FillSelected : Color.Transparent,
                Dimens.PillRadius));
            items[index].ContentDescription = selected ? $"{items[index].Text}，已选中" : items[index].Text;
        }
    }
}
