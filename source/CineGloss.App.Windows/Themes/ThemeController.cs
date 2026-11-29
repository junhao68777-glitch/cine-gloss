using CineGloss.Core.Abstractions;
using CineGloss.Presentation.Threading;
using Microsoft.UI;
using Microsoft.UI.Windowing;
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
    private FrameworkElement? trackedContent;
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
            window.ContentRoot.ActualThemeChanged += OnThemeChanged;
            window.ContentRoot.Navigated += OnRootNavigated;
        }

        window.ContentRoot.RequestedTheme = settings.Current.Appearance.Theme switch
        {
            AppTheme.Light => ElementTheme.Light,
            AppTheme.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default
        };

        TrackCurrentContent();
        UpdateTitleBarButtons();
    }

    private void OnSettingsChanged(object? sender, EventArgs e) =>
        dispatcher.Post(Apply);

    private void OnThemeChanged(FrameworkElement sender, object args) =>
        UpdateTitleBarButtons();

    private void OnContentLoaded(object sender, RoutedEventArgs e) =>
        UpdateTitleBarButtons();

    private void OnRootNavigated(object sender, NavigationEventArgs e)
    {
        TrackCurrentContent();
        UpdateTitleBarButtons();
    }

    private void TrackCurrentContent()
    {
        var current = window.ContentRoot.Content as FrameworkElement;
        if (ReferenceEquals(trackedContent, current))
            return;

        if (trackedContent is not null)
        {
            trackedContent.ActualThemeChanged -= OnThemeChanged;
            trackedContent.Loaded -= OnContentLoaded;
        }

        trackedContent = current;
        if (trackedContent is not null)
        {
            trackedContent.ActualThemeChanged += OnThemeChanged;
            trackedContent.Loaded += OnContentLoaded;
        }
    }

    internal void UpdateTitleBarButtons()
    {
        if (disposed)
            return;

        var titleBar = window.AppWindow.TitleBar;
        var dark = IsDarkActive();
        var fg = dark ? DarkForeground : LightForeground;
        var inactiveFg = dark ? DarkInactiveForeground : LightInactiveForeground;
        var theme = dark ? ElementTheme.Dark : ElementTheme.Light;
        var hoverBg = BrowseBrushes.GetColor(theme, "BrowseHoverBrush");
        var pressedBg = BrowseBrushes.GetColor(theme, "BrowseSelectedBrush");

        titleBar.PreferredTheme = dark ? TitleBarTheme.Dark : TitleBarTheme.Light;
        titleBar.ButtonForegroundColor = fg;
        titleBar.ButtonInactiveForegroundColor = inactiveFg;
        titleBar.ButtonHoverForegroundColor = fg;
        titleBar.ButtonPressedForegroundColor = fg;
        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        titleBar.ButtonHoverBackgroundColor = hoverBg;
        titleBar.ButtonPressedBackgroundColor = pressedBg;
    }

    private bool IsDarkActive()
    {
        if (window.ContentRoot.Content is FrameworkElement content)
        {
            if (content.RequestedTheme == ElementTheme.Dark)
                return true;
            if (content.RequestedTheme == ElementTheme.Light)
                return false;
        }

        return window.ContentRoot.RequestedTheme switch
        {
            ElementTheme.Dark => true,
            ElementTheme.Light => false,
            _ => window.ContentRoot.ActualTheme == ElementTheme.Dark
        };
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        if (trackedContent is not null)
        {
            trackedContent.ActualThemeChanged -= OnThemeChanged;
            trackedContent.Loaded -= OnContentLoaded;
            trackedContent = null;
        }
        if (subscribed)
        {
            settings.Changed -= OnSettingsChanged;
            window.ContentRoot.ActualThemeChanged -= OnThemeChanged;
            window.ContentRoot.Navigated -= OnRootNavigated;
            subscribed = false;
        }
    }
}
