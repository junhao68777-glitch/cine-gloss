using Android.App;
using Android.Content.PM;
using Android.Views;

namespace CineGloss.App.Android.Player;

internal sealed class OrientationController(Activity activity) : OrientationEventListener(activity)
{
    private bool? requestedLandscape;

    public void FollowDevice()
    {
        if (requestedLandscape is null)
            activity.RequestedOrientation = ScreenOrientation.FullUser;
    }

    public void Toggle(bool landscape)
    {
        requestedLandscape = !landscape;
        activity.RequestedOrientation = landscape ? ScreenOrientation.Portrait : ScreenOrientation.SensorLandscape;
        Enable();
    }

    public override void OnOrientationChanged(int orientation)
    {
        if (requestedLandscape is not { } landscape || orientation < 0)
            return;

        var side = orientation is >= 60 and <= 120 or >= 240 and <= 300;
        var upright = orientation is <= 30 or >= 330;
        if (landscape ? !side : !upright)
            return;

        requestedLandscape = null;
        Disable();
        FollowDevice();
    }
}
