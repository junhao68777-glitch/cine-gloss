using Android.Content;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player.Translate;

internal sealed class TranslateSheet : FrameLayout
{
    private readonly LinearLayout sheet;
    private readonly FrameLayout content;
    private readonly Action onDismiss;
    private float downY;
    private bool dragging;

    public TranslateSheet(Context context, TranslatePanelView panel, Action onDismiss) : base(context)
    {
        this.onDismiss = onDismiss;
        SetBackgroundColor(Palette.Scrim);
        Clickable = true;
        Visibility = ViewStates.Gone;
        Click += (_, _) => onDismiss();

        sheet = new LinearLayout(context) { Orientation = Orientation.Vertical, Clickable = true };
        var radii = new float[8];
        var r = Dimens.Dp(context, 22);
        radii[0] = radii[1] = radii[2] = radii[3] = r;
        var bg = new GradientDrawable();
        bg.SetColor(Palette.PanelBackground);
        bg.SetCornerRadii(radii);
        bg.SetStroke(Dimens.Dp(context, Dimens.Hairline), Palette.Divider);
        sheet.Background = bg;
        sheet.Elevation = Dimens.Dp(context, 16);

        var handleBar = new FrameLayout(context);
        handleBar.SetPadding(0, Dimens.Dp(context, 8), 0, Dimens.Dp(context, 4));
        var handle = new View(context) { Background = ControlHelpers.Shape(context, Palette.FillSelected, 999) };
        handleBar.AddView(handle, new LayoutParams(Dimens.Dp(context, 36), Dimens.Dp(context, 4), GravityFlags.Center));
        handleBar.Touch += OnHandleTouch;
        sheet.AddView(handleBar, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        var header = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        header.SetGravity(GravityFlags.CenterVertical);
        header.SetPadding(Dimens.Dp(context, 16), Dimens.Dp(context, 2), Dimens.Dp(context, 10), Dimens.Dp(context, 6));
        var title = new TextView(context) { Text = "翻译" };
        TextStyles.ApplyFont(title, 17, 700);
        title.SetTextColor(Palette.White);
        header.AddView(title, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        var closeBtn = new PlaybackIconButton(context, 48, 22);
        closeBtn.SetIcon(Resource.Drawable.ic_x, "关闭");
        closeBtn.Click += (_, _) => onDismiss();
        header.AddView(closeBtn);
        header.Touch += OnHandleTouch;
        sheet.AddView(header, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        content = new FrameLayout(context);
        sheet.AddView(content, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1f));

        var screenHeight = context.Resources?.DisplayMetrics?.HeightPixels ?? 0;
        AddView(sheet, new LayoutParams(ViewGroup.LayoutParams.MatchParent,
            (int)(screenHeight * Dimens.TranslationSheetHeightRatio), GravityFlags.Bottom));
        SetContent(panel);
    }

    public bool IsOpen => Visibility == ViewStates.Visible;

    public void SetContent(View? view)
    {
        content.RemoveAllViews();
        if (view is null)
            return;
        if (view.Parent is ViewGroup parent)
            parent.RemoveView(view);
        content.AddView(view, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
    }

    public void Show(bool animate)
    {
        var screenHeight = Context!.Resources?.DisplayMetrics?.HeightPixels ?? 0;
        if (sheet.LayoutParameters is LayoutParams lp && screenHeight > 0)
        {
            lp.Height = (int)(screenHeight * Dimens.TranslationSheetHeightRatio);
            sheet.LayoutParameters = lp;
        }
        Visibility = ViewStates.Visible;
        sheet.Animate()?.Cancel();
        if (animate)
        {
            sheet.TranslationY = lpHeight();
            sheet.Animate()!.TranslationY(0).SetDuration(220).Start();
        }
        else
        {
            sheet.TranslationY = 0;
        }
    }

    public void Hide()
    {
        sheet.Animate()?.Cancel();
        sheet.TranslationY = 0;
        Visibility = ViewStates.Gone;
    }

    private float lpHeight() => sheet.Height > 0 ? sheet.Height : (Context!.Resources?.DisplayMetrics?.HeightPixels ?? 800) * 0.88f;

    private void OnHandleTouch(object? sender, TouchEventArgs e)
    {
        var ev = e.Event;
        if (ev is null)
            return;
        switch (ev.ActionMasked)
        {
            case MotionEventActions.Down:
                downY = ev.RawY;
                dragging = true;
                e.Handled = true;
                break;
            case MotionEventActions.Move:
                if (dragging)
                    sheet.TranslationY = Math.Max(0, ev.RawY - downY);
                e.Handled = true;
                break;
            case MotionEventActions.Up:
            case MotionEventActions.Cancel:
                if (dragging)
                {
                    dragging = false;
                    if (ev.RawY - downY > Dimens.Dp(Context!, 110))
                        onDismiss();
                    else
                        sheet.Animate()!.TranslationY(0).SetDuration(160).Start();
                }
                e.Handled = true;
                break;
        }
    }
}
