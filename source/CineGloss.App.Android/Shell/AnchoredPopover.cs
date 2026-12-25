using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Shell;

/// <summary>Titled card under the top-right status badges; tapping outside dismisses it.</summary>
internal abstract class AnchoredPopover : FrameLayout
{
    private bool tablet;
    private int topMarginPx;

    protected AnchoredPopover(Context context, string title, Action onDismiss) : base(context)
    {
        Clickable = true;
        Visibility = ViewStates.Gone;
        Click += (_, _) => onDismiss();

        Card = new LinearLayout(context)
        {
            Orientation = Orientation.Vertical,
            Clickable = true,
            Elevation = Dp(16)
        };
        var background = ControlHelpers.Shape(context, Palette.MenuBackground, 16);
        background.SetStroke(Dp(Dimens.Hairline), Palette.Divider);
        Card.Background = background;
        Card.SetPadding(Dp(16), Dp(14), Dp(16), Dp(14));

        Heading = ControlHelpers.Text(context, title, TextRole.BodyStrong);
        TextStyles.ApplyFont(Heading, 14.5f, 700);
        Heading.SetTextColor(Palette.White);
        Card.AddView(Heading);

        AddView(Card);
        ApplyCardLayout();
    }

    protected LinearLayout Card { get; }
    protected TextView Heading { get; }

    public bool IsOpen => Visibility == ViewStates.Visible;

    public void SetLayout(bool isTablet, int topMargin)
    {
        if (tablet == isTablet && topMarginPx == topMargin)
            return;
        tablet = isTablet;
        topMarginPx = topMargin;
        ApplyCardLayout();
    }

    protected void Open()
    {
        Visibility = ViewStates.Visible;
        BringToFront();
    }

    public void Hide() => Visibility = ViewStates.Gone;

    protected int Dp(float value) => Dimens.Dp(Context!, value);

    private void ApplyCardLayout() => Card.LayoutParameters = tablet
        ? new LayoutParams(Dp(380), ViewGroup.LayoutParams.WrapContent, GravityFlags.Top | GravityFlags.Right)
        {
            RightMargin = Dp(Dimens.TabletPageMargin),
            TopMargin = topMarginPx
        }
        : new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, GravityFlags.Top)
        {
            LeftMargin = Dp(12),
            RightMargin = Dp(12),
            TopMargin = topMarginPx
        };
}
