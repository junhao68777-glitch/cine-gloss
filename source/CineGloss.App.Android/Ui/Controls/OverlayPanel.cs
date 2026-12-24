using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Theme;

namespace CineGloss.App.Android.Ui.Controls;

internal interface IOverlayPage
{
    void LayoutFor(bool tablet, int availableHeight);
    void Back();
    void Close();
}

internal sealed class OverlayPanel : FrameLayout
{
    private readonly MaxHeightPanel panel;
    private readonly View footerDivider;

    public LinearLayout Header { get; }
    public IconButton BackButton { get; }
    public TextView TitleView { get; }
    public ScrollView Scroll { get; }
    public LinearLayout Content { get; }
    public LinearLayout Footer { get; }

    public OverlayPanel(Context context, string titleText, Action onBack) : base(context)
    {
        panel = new MaxHeightPanel(context) { Orientation = Orientation.Vertical, Clickable = true };

        Header = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        Header.SetGravity(GravityFlags.CenterVertical);
        BackButton = new IconButton(context);
        BackButton.Click += (_, _) => onBack();
        Header.AddView(BackButton);
        TitleView = ControlHelpers.Text(context, titleText, TextRole.SettingsSubTitle);
        Header.AddView(TitleView);
        panel.AddView(Header);

        Scroll = new ScrollView(context) { VerticalScrollBarEnabled = false };
        Content = new LinearLayout(context) { Orientation = Orientation.Vertical };
        var inset = Dimens.Dp(context, Dimens.PhonePageMargin);
        Content.SetPadding(inset, Dimens.Dp(context, Dimens.Space10), inset, inset);
        Scroll.AddView(Content);
        panel.AddView(Scroll, new LinearLayout.LayoutParams(LayoutParams.MatchParent, 0, 1));

        footerDivider = new View(context);
        footerDivider.SetBackgroundColor(Palette.Divider);
        panel.AddView(footerDivider, new LinearLayout.LayoutParams(LayoutParams.MatchParent, Dimens.Dp(context, Dimens.Hairline)));

        Footer = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        Footer.SetPadding(inset, Dimens.Dp(context, Dimens.Space12), inset, Dimens.Dp(context, Dimens.Space22));
        panel.AddView(Footer);

        AddView(panel, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent, GravityFlags.Center));
        FocusableInTouchMode = true;
        Clickable = true;
    }

    public void SetFooterVisible(bool visible)
    {
        var state = visible ? ViewStates.Visible : ViewStates.Gone;
        footerDivider.Visibility = state;
        Footer.Visibility = state;
    }

    public void LayoutFor(bool tablet, int availableHeight, bool showCloseOnTablet = false, float tabletContentTop = Dimens.Space14)
    {
        var context = Context!;
        SetBackgroundColor(tablet ? Palette.DialogScrim : Palette.Background);
        var panelWidth = tablet ? Dimens.Dp(context, Dimens.DialogWidth) : LayoutParams.MatchParent;
        if (tablet)
        {
            var shape = ControlHelpers.Shape(context, Palette.PanelBackground, Dimens.ControlRadius);
            shape.SetStroke(Dimens.Dp(context, Dimens.Hairline), Palette.Divider);
            panel.Background = shape;
        }
        else
        {
            panel.Background = null;
        }
        panel.ClipToOutline = tablet;

        if (showCloseOnTablet && tablet)
        {
            BackButton.Visibility = ViewStates.Visible;
            BackButton.SetIcon(Resource.Drawable.ic_x, "关闭");
            Header.RemoveView(BackButton);
            Header.RemoveView(TitleView);
            TitleView.LayoutParameters = new LinearLayout.LayoutParams(0, LayoutParams.WrapContent, 1f);
            Header.AddView(TitleView);
            Header.AddView(BackButton);
            Header.SetPadding(
                Dimens.Dp(context, Dimens.Space24),
                Dimens.Dp(context, Dimens.Space18),
                Dimens.Dp(context, Dimens.Space14),
                Dimens.Dp(context, Dimens.Space4));
        }
        else
        {
            Header.RemoveView(BackButton);
            Header.RemoveView(TitleView);
            TitleView.LayoutParameters = new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent);
            Header.AddView(BackButton);
            Header.AddView(TitleView);
            BackButton.Visibility = tablet ? ViewStates.Gone : ViewStates.Visible;
            Header.SetPadding(
                Dimens.Dp(context, tablet ? Dimens.Space24 : Dimens.Space8),
                tablet ? Dimens.Dp(context, Dimens.Space22) : 0,
                0,
                Dimens.Dp(context, tablet ? Dimens.Space4 : Dimens.Space10));
        }

        TextStyles.Apply(TitleView, tablet ? TextRole.ConnectTitle : TextRole.SettingsSubTitle);
        var inset = Dimens.Dp(context, tablet ? Dimens.Space24 : Dimens.PhonePageMargin);
        Content.SetPadding(
            inset,
            Dimens.Dp(context, tablet ? tabletContentTop : Dimens.Space10),
            inset,
            Dimens.Dp(context, tablet ? Dimens.Space24 : Dimens.Space20));
        panel.MaxHeight = tablet && availableHeight > 0 ? (int)(availableHeight * Dimens.ConnectDialogHeightRatio) : null;
        panel.LayoutParameters = new FrameLayout.LayoutParams(panelWidth,
            tablet ? LayoutParams.WrapContent : LayoutParams.MatchParent, GravityFlags.Center);
    }

    private sealed class MaxHeightPanel(Context context) : LinearLayout(context)
    {
        public int? MaxHeight { get; set; }

        protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
        {
            if (MaxHeight is { } limit)
                heightMeasureSpec = MeasureSpec.MakeMeasureSpec(Math.Min(limit, MeasureSpec.GetSize(heightMeasureSpec)),
                    MeasureSpecMode.AtMost);
            base.OnMeasure(widthMeasureSpec, heightMeasureSpec);
        }
    }
}
