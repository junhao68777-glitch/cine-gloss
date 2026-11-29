using CineGloss.Core.Abstractions;
using CineGloss.Presentation.Threading;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Navigation;
using Windows.UI;

namespace CineGloss.App.Windows.Themes;

internal sealed class ThemeController : IDisposable
{
    private static readonly Color LightForeground = Color.FromArgb(0xFF, 0x1B, 0x1B, 0x1F);
    private static readonly Color LightInactiveForeground = Color.FromArgb(0xFF, 0x60, 0x60, 0x68);
    private static readonly Color DarkForeground = Color.FromArgb(0xFF, 0xEC, 0xEC, 0xF0);
    private static readonly Color DarkInactiveForeground = Color.FromArgb(0xFF, 0xA8, 0xA8, 0xB2);

    private readonly MainWindow window;
    private readonly ISettingsStore settings;
    private readonly IUiDispatcher dispatcher;
    private bool subscribed;
    private bool disposed;

    public ThemeController(MainWindow window, ISettingsStore settings, IUiDispatcher dispatcher)
    {
        this.window = window;
        this.settings = settings;
        this.dispatcher = dispatcher;
    }

    public void Apply()
    {
        if (disposed)
            return;

        if (!subscribed)
        {
            subscribed = true;
            settings.Changed += OnSettingsChanged;
            window.ContentRoot.ActualThemeChanged += OnThemeOrNavigationChanged;
            window.ContentRoot.Navigated += OnRootNavigated;
        }

        window.ContentRoot.RequestedTheme = settings.Current.Appearance.Theme switch
        {
            AppTheme.Light => ElementTheme.Light,
            AppTheme.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default
        };

        UpdateTitleBarButtons();
    }

    private void OnSettingsChanged(object? sender, EventArgs e) =>
        dispatcher.Post(Apply);

    private void OnThemeOrNavigationChanged(FrameworkElement sender, object args) =>
        UpdateTitleBarButtons();

    private void OnRootNavigated(object sender, NavigationEventArgs e) =>
        UpdateTitleBarButtons();

    private void UpdateTitleBarButtons()
    {
        if (disposed)
            return;

        var titleBar = window.AppWindow.TitleBar;
        var activeTheme = (window.ContentRoot.Content as FrameworkElement)?.ActualTheme ?? window.ContentRoot.ActualTheme;
        var dark = activeTheme == ElementTheme.Dark;
        var fg = dark ? DarkForeground : LightForeground;
        var inactiveFg = dark ? DarkInactiveForeground : LightInactiveForeground;
        var hoverBg = BrowseBrushes.GetColor(dark ? ElementTheme.Dark : ElementTheme.Light, "BrowseHoverBrush");

        titleBar.ButtonForegroundColor = fg;
        titleBar.ButtonInactiveForegroundColor = inactiveFg;
        titleBar.ButtonHoverForegroundColor = fg;
        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        titleBar.ButtonHoverBackgroundColor = hoverBg;
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        if (subscribed)
        {
            settings.Changed -= OnSettingsChanged;
            window.ContentRoot.ActualThemeChanged -= OnThemeOrNavigationChanged;
            window.ContentRoot.Navigated -= OnRootNavigated;
            subscribed = false;
        }
    }
}
