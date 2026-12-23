using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Threading;
using ITimer = CineGloss.Presentation.Threading.ITimer;

namespace CineGloss.App.Android.Player;

internal sealed class LevelIndicator : FrameLayout
{
    private readonly TextView text;
    private readonly ITimer dismiss;

    public LevelIndicator(Context context, ITimerFactory timers, int icon) : base(context)
    {
        Background = ControlHelpers.Shape(context, Palette.Frosted, 18);
        var row = new LinearLayout(context);
        row.SetGravity(GravityFlags.Center);
        row.SetPadding(Dimens.Dp(context, 16), Dimens.Dp(context, 12), Dimens.Dp(context, 16), Dimens.Dp(context, 12));
        var image = new ImageView(context);
        image.SetImageResource(icon);
        image.SetColorFilter(Palette.Text);
        var size = Dimens.Dp(context, 20);
        row.AddView(image, new LinearLayout.LayoutParams(size, size) { RightMargin = Dimens.Dp(context, 8) });
        text = ControlHelpers.Text(context, string.Empty, TextRole.Button);
        row.AddView(text);
        AddView(row);
        Visibility = ViewStates.Invisible;
        dismiss = timers.Create(TimeSpan.FromMilliseconds(800), repeating: false);
        dismiss.Tick += (_, _) => Animate()!.Alpha(0).SetDuration(Motion.Fast);
    }

    public void Show(double level, bool final)
    {
        dismiss.Stop();
        Animate()?.Cancel();
        Visibility = ViewStates.Visible;
        Alpha = 1;
        text.Text = FormattableString.Invariant($"{level:P0}");
        if (final)
            dismiss.Start();
    }

    public void Hide()
    {
        dismiss.Stop();
        Animate()?.Cancel();
        Visibility = ViewStates.Invisible;
    }

    public void Release() => dismiss.Dispose();
}
