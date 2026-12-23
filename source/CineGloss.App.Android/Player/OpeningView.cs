using Android.Content;
using Android.Content.Res;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Threading;
using ITimer = CineGloss.Presentation.Threading.ITimer;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player;

internal sealed class OpeningView : LinearLayout
{
    private readonly TextView label;
    private readonly ITimer slowTimer;
    private bool showing;

    public OpeningView(Context context, ITimerFactory timers) : base(context)
    {
        Orientation = Orientation.Vertical;
        SetGravity(GravityFlags.Center);
        Clickable = false;
        Focusable = false;
        ImportantForAccessibility = ImportantForAccessibility.Yes;

        var spinner = new ProgressBar(context) { Indeterminate = true };
        spinner.IndeterminateTintList = ColorStateList.ValueOf(Palette.SecondaryText);
        var spinnerSize = Dimens.Dp(context, 34);
        AddView(spinner, new LayoutParams(spinnerSize, spinnerSize));

        label = ControlHelpers.Text(context, "正在打开…", TextRole.BodyStrong);
        label.SetTextColor(Palette.SecondaryText);
        label.Gravity = GravityFlags.Center;
        AddView(label, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, 14)
        });

        slowTimer = timers.Create(TimeSpan.FromSeconds(8), repeating: false);
        slowTimer.Tick += (_, _) =>
        {
            if (showing)
                label.Text = "服务器响应较慢，还在等待…";
        };
        Visibility = ViewStates.Gone;
    }

    public void Show()
    {
        if (showing)
            return;
        showing = true;
        label.Text = "正在打开…";
        Visibility = ViewStates.Visible;
        slowTimer.Start();
    }

    public void Hide()
    {
        if (!showing)
            return;
        showing = false;
        slowTimer.Stop();
        Visibility = ViewStates.Gone;
    }

    public void Release()
    {
        showing = false;
        slowTimer.Stop();
        slowTimer.Dispose();
    }
}
