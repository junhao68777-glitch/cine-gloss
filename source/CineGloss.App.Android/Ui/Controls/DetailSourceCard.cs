using Android.Content;
using Android.Text;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Theme;
using AndroidColor = Android.Graphics.Color;

namespace CineGloss.App.Android.Ui.Controls;

internal sealed class DotLabel : LinearLayout
{
    private readonly View dot;
    private readonly TextView label;

    public DotLabel(Context context, string text, AndroidColor dotColor, TextRole role) : base(context)
    {
        SetGravity(GravityFlags.CenterVertical);
        var size = Dimens.Dp(context, Dimens.StatusDot);
        dot = new View(context) { Background = ControlHelpers.Shape(context, dotColor, Dimens.PillRadius) };
        AddView(dot, new LayoutParams(size, size) { RightMargin = size });
        label = ControlHelpers.Text(context, text, role);
        AddView(label, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent));
    }

    public void Update(string text, AndroidColor dotColor)
    {
        label.Text = text;
        dot.Background = ControlHelpers.Shape(Context!, dotColor, Dimens.PillRadius);
    }

    public void SetPill()
    {
        var context = Context!;
        var inset = Dimens.Dp(context, Dimens.Space20);
        SetPadding(inset, 0, inset, 0);
        SetMinimumHeight(Dimens.Dp(context, Dimens.ButtonHeight));
        Background = ControlHelpers.Shape(context, Palette.Fill, Dimens.PillRadius);
    }
}

internal sealed class DetailSourceCard : LinearLayout
{
    public DetailSourceCard(Context context, string title, string location, string specification,
        bool local, bool selected, bool available) : base(context)
    {
        Orientation = Orientation.Vertical;
        var horizontal = Dimens.Dp(context, Dimens.Space14);
        var vertical = Dimens.Dp(context, Dimens.Space12);
        var surface = ControlHelpers.Shape(context, Palette.Fill, Dimens.ListRadius);
        if (selected)
            surface.SetStroke(Dimens.Dp(context, Dimens.SelectedStroke), Palette.White);
        Background = surface;
        SetPadding(horizontal, vertical, horizontal, vertical);

        var header = new LinearLayout(context);
        header.SetGravity(GravityFlags.Top);
        var icon = new ImageView(context);
        icon.SetImageResource(local ? Resource.Drawable.ic_folder : Resource.Drawable.ic_server);
        icon.SetColorFilter(Palette.Text);
        var iconSize = Dimens.Dp(context, Dimens.Space18);
        header.AddView(icon, new LayoutParams(iconSize, iconSize) { RightMargin = Dimens.Dp(context, Dimens.Space8) });
        header.AddView(ControlHelpers.Text(context, title, TextRole.EpisodeTitle),
            new LayoutParams(0, LayoutParams.WrapContent, 1));
        if (selected)
            header.AddView(ControlHelpers.Text(context, "将播放这一份", TextRole.Score),
                new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
                {
                    LeftMargin = Dimens.Dp(context, Dimens.Space8)
                });
        AddView(header);
        var address = ControlHelpers.Text(context, location, TextRole.FaintCaption);
        address.Typeface = global::Android.Graphics.Typeface.Monospace;
        address.SetSingleLine();
        address.Ellipsize = TextUtils.TruncateAt.End;
        var gap = Dimens.Dp(context, Dimens.Space4);
        AddView(address, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = gap, BottomMargin = gap
        });
        var detail = ControlHelpers.Text(context, available ? specification : "服务器离线", TextRole.Caption);
        if (!available)
            detail.SetTextColor(Palette.DangerText);
        AddView(detail);
        Enabled = available;
        Clickable = true;
        Focusable = true;
        ControlHelpers.AddPressFeedback(this);
    }
}
