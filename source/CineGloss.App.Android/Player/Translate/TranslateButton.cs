using Android.Animation;
using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Player.Translation;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player.Translate;

internal sealed class TranslateButton : FrameLayout
{
    private readonly LinearLayout pill;
    private readonly View dot;
    private readonly TextView label;
    private ObjectAnimator? blink;
    private ControlDot currentDot;

    public TranslateButton(Context context, bool compactPortrait = false) : base(context)
    {
        Clickable = true;
        Focusable = true;
        SetMinimumHeight(Dimens.Dp(context, 48));
        SetMinimumWidth(Dimens.Dp(context, 48));

        pill = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        pill.SetGravity(GravityFlags.Center);
        pill.Background = ControlHelpers.Shape(context, Palette.Fill, Dimens.PillRadius);
        var hPad = Dimens.Dp(context, compactPortrait ? 10 : 12);
        pill.SetPadding(hPad, 0, hPad, 0);

        dot = new View(context) { Visibility = ViewStates.Gone };
        var dotSize = Dimens.Dp(context, 7);
        pill.AddView(dot, new LinearLayout.LayoutParams(dotSize, dotSize)
        {
            RightMargin = Dimens.Dp(context, 6)
        });

        label = ControlHelpers.Text(context, "翻译 · 0%", TextRole.ButtonSmall);
        label.SetSingleLine();
        label.SetTextColor(Palette.Text);
        if (compactPortrait)
            TextStyles.ApplyFont(label, 12, 600);
        pill.AddView(label);

        AddView(pill, new LayoutParams(ViewGroup.LayoutParams.WrapContent, Dimens.Dp(context, 34), GravityFlags.Center));
        ControlHelpers.AddPressFeedback(this);
    }

    public void Update(string text, ControlDot dotKind, bool enabled)
    {
        label.Text = text;
        ContentDescription = text;
        Enabled = enabled;
        Alpha = enabled ? 1f : 0.35f;

        if (dotKind == currentDot)
            return;
        currentDot = dotKind;
        StopBlink();

        if (dotKind == ControlDot.None)
        {
            dot.Visibility = ViewStates.Gone;
            dot.Alpha = 1f;
            return;
        }

        dot.Visibility = ViewStates.Visible;
        var color = dotKind switch
        {
            ControlDot.Running => Palette.Accent,
            ControlDot.Waiting => Palette.Warning,
            ControlDot.Done => Palette.Success,
            ControlDot.Failed => Palette.Danger,
            _ => Palette.FaintText
        };
        dot.Background = ControlHelpers.Shape(Context!, color, Dimens.PillRadius);
        dot.Alpha = 1f;

        if (dotKind == ControlDot.Running)
            StartBlink();
    }

    // The animation setting may have changed while the app was away.
    protected override void OnWindowVisibilityChanged(ViewStates visibility)
    {
        base.OnWindowVisibilityChanged(visibility);
        if (visibility == ViewStates.Visible && currentDot == ControlDot.Running)
            StartBlink();
    }

    protected override void OnDetachedFromWindow()
    {
        StopBlink();
        base.OnDetachedFromWindow();
    }

    private void StartBlink()
    {
        StopBlink();
        if (!Motion.Enabled)
            return;
        blink = ObjectAnimator.OfFloat(dot, "alpha", 1f, 0.35f);
        blink!.SetDuration(700);
        blink.RepeatCount = ValueAnimator.Infinite;
        blink.RepeatMode = ValueAnimatorRepeatMode.Reverse;
        blink.Start();
    }

    private void StopBlink()
    {
        if (blink is null)
            return;
        blink.Cancel();
        blink.Dispose();
        blink = null;
        dot.Alpha = 1f;
    }
}
