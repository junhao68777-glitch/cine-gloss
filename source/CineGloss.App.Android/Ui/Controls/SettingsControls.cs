using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Theme;

namespace CineGloss.App.Android.Ui.Controls;

public sealed class OutlineChip : TextView
{
    public OutlineChip(Context context, string text) : base(context)
    {
        Text = text;
        Gravity = GravityFlags.Center;
        TextStyles.Apply(this, TextRole.Score);
        SetTextColor(Palette.SecondaryText);
        SetHeight(Dimens.Dp(context, Dimens.Space24));
        var pad = Dimens.Dp(context, Dimens.Space8);
        SetPadding(pad, 0, pad, 0);
        var background = ControlHelpers.Shape(context, Color.Transparent, Dimens.Space6);
        background.SetStroke(Dimens.Dp(context, Dimens.Hairline), Palette.FillSelected);
        Background = background;
    }
}

public sealed class SettingsGroup : LinearLayout
{
    public SettingsGroup(Context context, float radius = Dimens.ListRadius) : base(context)
    {
        Orientation = Orientation.Vertical;
        Background = ControlHelpers.Shape(context, Palette.Fill, radius);
        ClipToOutline = true;
    }

    public void AddRow(string title, string? description, View? trailing, Action? click)
    {
        var context = Context!;
        var row = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        row.SetGravity(GravityFlags.CenterVertical);
        var horizontal = Dimens.Dp(context, Dimens.Space16);
        var vertical = Dimens.Dp(context, Dimens.Space10);
        row.SetPadding(horizontal, vertical, horizontal, vertical);
        row.SetMinimumHeight(Dimens.Dp(context, Dimens.SettingsRowHeight));
        var text = new LinearLayout(context) { Orientation = Orientation.Vertical };
        text.AddView(ControlHelpers.Text(context, title, TextRole.SettingsGroupTitle));
        if (!string.IsNullOrEmpty(description))
            text.AddView(ControlHelpers.Text(context, description, TextRole.FaintCaption), new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
            {
                TopMargin = Dimens.Dp(context, Dimens.Space2)
            });
        row.AddView(text, new LayoutParams(0, LayoutParams.WrapContent, 1f));
        if (trailing is not null)
            row.AddView(trailing, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
            {
                LeftMargin = horizontal
            });
        if (click is not null)
        {
            row.Clickable = true;
            row.Focusable = true;
            row.Click += (_, _) => click();
            ControlHelpers.AddPressFeedback(row);
        }
        AddRowView(row);
    }

    public void AddRowView(View row)
    {
        if (ChildCount > 0)
            AddView(new View(Context) { Background = new global::Android.Graphics.Drawables.ColorDrawable(Palette.Divider) },
                new LayoutParams(LayoutParams.MatchParent, Dimens.Dp(Context!, Dimens.Hairline)));
        AddView(row, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
    }
}
