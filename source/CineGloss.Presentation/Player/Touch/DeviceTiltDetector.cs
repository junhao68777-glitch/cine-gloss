namespace CineGloss.Presentation.Player.Touch;

/// <summary>
/// Tells how a phone is held from accelerometer readings (m/s², device axes). It answers only when the device is
/// clearly raised and has stayed that way, which is stricter than the system's own rotation, so following the device
/// again after an answer never turns the screen back. A real sensor always jitters, so frozen readings are ignored:
/// some systems feed apps a constant, made-up one.
/// </summary>
public sealed class DeviceTiltDetector
{
    private const double MinInPlaneGravity = 5.6; // raised about 35 degrees from lying flat
    private const double MinAxisRatio = 2;
    private const long SettleMs = 500;

    private bool? candidate;
    private long since;
    private (double X, double Y) first;
    private bool varied;

    public void Reset() => candidate = null;

    /// <summary>True for landscape, false for portrait, null while flat, diagonal or still settling.</summary>
    public bool? Update(double x, double y, long timeMs)
    {
        var across = Math.Abs(x);
        var along = Math.Abs(y);
        bool? held = Math.Sqrt(x * x + y * y) < MinInPlaneGravity ? null
            : across >= along * MinAxisRatio ? true
            : along >= across * MinAxisRatio ? false
            : null;
        if (held != candidate)
        {
            candidate = held;
            since = timeMs;
            first = (x, y);
            varied = false;
        }
        varied |= first != (x, y);
        return varied && timeMs - since >= SettleMs ? candidate : null;
    }
}
