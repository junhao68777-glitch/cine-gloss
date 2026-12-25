using Android.Animation;
using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Shell;

namespace CineGloss.App.Android.Shell;

internal sealed class TranslationTasksBadge : LinearLayout
{
    private readonly View dot;
    private readonly TextView label;
    private ValueAnimator? blink;
    private bool blinking;

    public TranslationTasksBadge(Context context) : base(context)
    {
        Orientation = Orientation.Horizontal;
        SetGravity(GravityFlags.CenterVertical);
        SetPadding(Dimens.Dp(context, 12), 0, Dimens.Dp(context, 12), 0);
        SetMinimumHeight(Dimens.Dp(context, 34));
        Background = ControlHelpers.Shape(context, Palette.FillSecondary, Dimens.PillRadius);
        Clickable = true;
        Focusable = true;
        Visibility = ViewStates.Gone;
        ControlHelpers.AddPressFeedback(this);

        var dotSize = Dimens.Dp(context, 7);
        dot = new View(context);
        AddView(dot, new LayoutParams(dotSize, dotSize)
        {
            RightMargin = Dimens.Dp(context, 7)
        });

        label = ControlHelpers.Text(context, string.Empty, TextRole.ButtonSmall);
        TextStyles.ApplyFont(label, 12.5f, 600);
        label.SetTextColor(Palette.White);
        AddView(label, new LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent));
    }

    public void Bind(TranslationTasksViewModel vm)
    {
        Visibility = vm.IsVisible ? ViewStates.Visible : ViewStates.Gone;
        if (!vm.IsVisible)
        {
            StopBlink();
            return;
        }

        label.Text = vm.BadgeText;
        ContentDescription = vm.BadgeText;
        var isWaiting = vm.BadgeText.StartsWith("等待", StringComparison.Ordinal);
        var color = vm.IsRunning ? Palette.Accent : isWaiting ? Palette.Warning : Palette.FaintText;
        dot.Background = ControlHelpers.Shape(Context!, color, Dimens.PillRadius);

        if (vm.IsRunning && WindowVisibility == ViewStates.Visible)
            StartBlink();
        else
            StopBlink();
    }

    protected override void OnWindowVisibilityChanged(ViewStates visibility)
    {
        base.OnWindowVisibilityChanged(visibility);
        if (visibility != ViewStates.Visible)
            StopBlink();
        else if (blinking)
            StartBlink();
    }

    protected override void OnDetachedFromWindow()
    {
        StopBlink();
        base.OnDetachedFromWindow();
    }

    private void StartBlink()
    {
        blinking = true;
        if (!Motion.Enabled)
        {
            blink?.Cancel();
            blink?.Dispose();
            blink = null;
            dot.Alpha = 1f;
            return;
        }
        if (blink is { IsRunning: true })
            return;
        blink = ObjectAnimator.OfFloat(dot, "alpha", 1f, 0.3f)!;
        blink.SetDuration(800);
        blink.RepeatCount = ValueAnimator.Infinite;
        blink.RepeatMode = ValueAnimatorRepeatMode.Reverse;
        blink.Start();
    }

    private void StopBlink()
    {
        if (blink is not null)
        {
            blink.Cancel();
            blink.Dispose();
            blink = null;
        }
        dot.Alpha = 1f;
        blinking = false;
    }
}
