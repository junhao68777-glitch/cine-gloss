using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace CineGloss.App.Windows.Themes;

/// <summary>The app is dark only (UX-VIS-01); this pins the root theme and the caption button colors.</summary>
internal static class ThemeController
{
    public static void Apply(MainWindow window)
    {
        window.ContentRoot.RequestedTheme = ElementTheme.Dark;
        window.ContentRoot.FontFamily = (Microsoft.UI.Xaml.Media.FontFamily)Application.Current.Resources["CgFontFamily"];

        var titleBar = window.AppWindow.TitleBar;
        var text = Palette.Color("CgTextBrush");
        titleBar.PreferredTheme = TitleBarTheme.Dark;
        titleBar.ButtonForegroundColor = text;
        titleBar.ButtonInactiveForegroundColor = Palette.Color("CgSubBrush");
        titleBar.ButtonHoverForegroundColor = text;
        titleBar.ButtonPressedForegroundColor = text;
        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        titleBar.ButtonHoverBackgroundColor = Palette.Color("CgFill2Brush");
        titleBar.ButtonPressedBackgroundColor = Palette.Color("CgFill3Brush");
    }
}
