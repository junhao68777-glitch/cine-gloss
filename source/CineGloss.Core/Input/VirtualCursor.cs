using CineGloss.Core.Abstractions;

namespace CineGloss.Core.Input;

public readonly record struct CursorBox(double Left, double Top, double Right, double Bottom)
{
    public double CenterX => (Left + Right) / 2;
    public double CenterY => (Top + Bottom) / 2;
}

public static class VirtualCursor
{
    public const double DeadZone = .20, Exponent = 1.7;
    public static readonly TimeSpan MaxStep = TimeSpan.FromMilliseconds(50), HideAfter = TimeSpan.FromSeconds(3);

    public static bool IsActive(double stickX, double stickY) => double.Hypot(stickX, stickY) > DeadZone;

    public static (double X, double Y) Move(double x, double y, double stickX, double stickY,
        double pixelsPerSecond, TimeSpan elapsed, double width, double height)
    {
        var radius = double.Hypot(stickX, stickY);
        if (radius <= DeadZone)
            return (x, y);

        var strength = Math.Min((radius - DeadZone) / (1 - DeadZone), 1);
        var distance = Math.Pow(strength, Exponent) * pixelsPerSecond * Math.Clamp(elapsed.TotalSeconds, 0, MaxStep.TotalSeconds);
        return (Math.Clamp(x + stickX / radius * distance, 0, width),
            Math.Clamp(y - stickY / radius * distance, 0, height));
    }

    public static double PixelsPerSecond(GamepadCursorSpeed speed) => speed switch
    {
        GamepadCursorSpeed.Slow => 600,
        GamepadCursorSpeed.Fast => 1600,
        _ => 1000
    };
}
