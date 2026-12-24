namespace CineGloss.Presentation.Player.Touch;

/// <summary>
/// Full screen in the player. On phones landscape is full screen and can be forced from inside the app. Tablets only
/// follow the device: large screens letterbox a forced orientation instead of turning, and Android 16 ignores it.
/// </summary>
public sealed class PlayerOrientationPolicy(bool isTablet)
{
    /// <summary>The forced orientation (true = landscape), or null while the player follows the device.</summary>
    public bool? ForcedLandscape { get; private set; }

    public bool HasFullScreenButton => !isTablet;

    public bool BackLeavesFullScreen(bool landscape) => !isTablet && landscape;

    public void Force(bool landscape) => ForcedLandscape = landscape;

    /// <summary>
    /// Takes how the device is held and returns true when the player should follow it again. With auto-rotate off,
    /// following would snap back to the locked orientation, so the forced one stays.
    /// </summary>
    public bool OnDeviceHeld(bool landscape, bool autoRotate)
    {
        if (!autoRotate || ForcedLandscape != landscape)
            return false;
        ForcedLandscape = null;
        return true;
    }
}
