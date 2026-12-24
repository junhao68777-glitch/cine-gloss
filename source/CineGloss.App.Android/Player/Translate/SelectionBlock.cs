using Android.Content;
using Android.Text;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player.Translate;

internal sealed class SelectionBlock : LinearLayout
{
    private readonly TextView titleView;
    private readonly TextView valueView;
    private readonly ImageView chevron;

    public SelectionBlock(Context context, string title) : base(context)
    {
        Orientation = Orientation.Horizontal;
        SetGravity(GravityFlags.CenterVertical);
        Background = ControlHelpers.Shape(context, Palette.FillSecondary, 12);
        var hPad = Dimens.Dp(context, 12);
        var vPad = Dimens.Dp(context, 9);
        SetPadding(hPad, vPad, hPad, vPad);
        SetMinimumHeight(Dimens.Dp(context, 52));
        Clickable = true;
        Focusable = true;

        var textCol = new LinearLayout(context) { Orientation = Orientation.Vertical };
        titleView = ControlHelpers.Text(context, title, TextRole.FaintCaption);
        TextStyles.ApplyFont(titleView, 11, 500);
        titleView.SetTextColor(Palette.FaintText);
        valueView = ControlHelpers.Text(context, string.Empty, TextRole.BodyStrong);
        TextStyles.ApplyFont(valueView, 13, 600);
        valueView.SetTextColor(Palette.Text);
        valueView.SetSingleLine(true);
        valueView.Ellipsize = TextUtils.TruncateAt.End;
        textCol.AddView(titleView);
        textCol.AddView(valueView, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, 2)
        });
        AddView(textCol, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));

        chevron = new ImageView(context) { ImportantForAccessibility = ImportantForAccessibility.No };
        chevron.SetImageResource(Resource.Drawable.ic_down);
        chevron.SetColorFilter(Palette.SecondaryText);
        var iconSize = Dimens.Dp(context, 16);
        AddView(chevron, new LayoutParams(iconSize, iconSize)
        {
            LeftMargin = Dimens.Dp(context, 8)
        });
        ControlHelpers.AddPressFeedback(this);
    }

    public void SetState(string title, string value, bool canOpen, bool dimmed = false)
    {
        titleView.Text = title;
        valueView.Text = value;
        chevron.Visibility = canOpen ? ViewStates.Visible : ViewStates.Gone;
        Enabled = canOpen;
        Clickable = canOpen;
        Alpha = dimmed || !canOpen ? 0.55f : 1f;
        ContentDescription = $"{title}：{value}";
    }
}
