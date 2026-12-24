using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Hardware;
using Android.OS;
using Android.Provider;
using Android.Runtime;
using CineGloss.Presentation.Player.Touch;

namespace CineGloss.App.Android.Player;

/// <summary>
/// Applies <see cref="PlayerOrientationPolicy"/>. While an orientation is forced it watches how the device is held;
/// it reads the uncalibrated sensor itself because Xiaomi systems can feed an app that asked for portrait a constant,
/// perfectly upright accelerometer, and so an upright OrientationEventListener.
/// </summary>
internal sealed class OrientationController : Java.Lang.Object, ISensorEventListener
{
    private readonly Activity activity;
    private readonly PlayerOrientationPolicy policy;
    private readonly DeviceTiltDetector tilt = new();
    private readonly SensorManager? sensors;
    private bool listening;

    public OrientationController(Activity activity, bool isTablet)
    {
        this.activity = activity;
        policy = new PlayerOrientationPolicy(isTablet);
        sensors = (SensorManager?)activity.GetSystemService(Context.SensorService);
    }

    public bool HasFullScreenButton => policy.HasFullScreenButton;

    public bool BackLeavesFullScreen(bool landscape) => policy.BackLeavesFullScreen(landscape);

    public void FollowDevice()
    {
        if (policy.ForcedLandscape is null)
            activity.RequestedOrientation = ScreenOrientation.FullUser;
    }

    public void Force(bool landscape)
    {
        policy.Force(landscape);
        activity.RequestedOrientation = landscape ? ScreenOrientation.SensorLandscape : ScreenOrientation.Portrait;
        Start();
    }

    public void Start()
    {
        if (listening || policy.ForcedLandscape is null ||
            (sensors?.GetDefaultSensor(SensorType.AccelerometerUncalibrated) ?? sensors?.GetDefaultSensor(SensorType.Accelerometer))
                is not { } accelerometer)
            return;
        tilt.Reset();
        listening = sensors!.RegisterListener(this, accelerometer, SensorDelay.Ui);
    }

    public void Stop()
    {
        if (!listening)
            return;
        listening = false;
        sensors!.UnregisterListener(this);
    }

    public void OnAccuracyChanged(Sensor? sensor, [GeneratedEnum] SensorStatus accuracy) { }

    public void OnSensorChanged(SensorEvent? e)
    {
        if (!listening || e?.Values is not { Count: >= 2 } values ||
            tilt.Update(values[0], values[1], SystemClock.ElapsedRealtime()) is not { } landscape)
            return;
        var autoRotate = Settings.System.GetInt(activity.ContentResolver, Settings.System.AccelerometerRotation, 0) == 1;
        if (!policy.OnDeviceHeld(landscape, autoRotate))
            return;
        Stop();
        FollowDevice();
    }
}
