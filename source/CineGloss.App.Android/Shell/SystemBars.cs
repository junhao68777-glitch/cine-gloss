using Android.Views;
using AndroidX.Core.View;

namespace CineGloss.App.Android.Shell;

internal static class SystemBars
{
    public static void Configure(Window window)
    {
        WindowCompat.SetDecorFitsSystemWindows(window, false);
        if (!OperatingSystem.IsAndroidVersionAtLeast(35))
        {
            window.SetStatusBarColor(global::Android.Graphics.Color.Transparent);
            window.SetNavigationBarColor(global::Android.Graphics.Color.Transparent);
        }
        window.NavigationBarContrastEnforced = false;
        window.SetSoftInputMode(SoftInput.AdjustResize);
        if (WindowCompat.GetInsetsController(window, window.DecorView) is { } bars)
        {
            bars.AppearanceLightStatusBars = false;
            bars.AppearanceLightNavigationBars = false;
        }
    }
}
