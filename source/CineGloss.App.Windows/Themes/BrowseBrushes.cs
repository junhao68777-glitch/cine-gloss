using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace CineGloss.App.Windows.Themes;

internal static class BrowseBrushes
{
    private static ResourceDictionary? cachedDictionary;

    public static Brush Get(FrameworkElement scope, string key) =>
        Get(scope.ActualTheme, key);

    public static Brush Get(ElementTheme theme, string key)
    {
        var dictionary = ResolveThemeDictionary(theme);
        if (dictionary.TryGetValue(key, out var value) && value is Brush brush)
            return brush;

        throw new KeyNotFoundException($"Browse theme brush '{key}' was not found for theme '{theme}'.");
    }

    public static Color GetColor(ElementTheme theme, string key)
    {
        if (Get(theme, key) is SolidColorBrush solid)
            return solid.Color;

        throw new InvalidOperationException($"Browse theme brush '{key}' is not a SolidColorBrush.");
    }

    private static ResourceDictionary ResolveThemeDictionary(ElementTheme theme)
    {
        var browse = cachedDictionary ??= FindBrowseThemeDictionary();
        var themeKey = theme == ElementTheme.Dark ? "Dark" : "Light";
        if (browse.ThemeDictionaries.TryGetValue(themeKey, out var entry) && entry is ResourceDictionary dict)
            return dict;

        throw new KeyNotFoundException($"BrowseTheme.xaml does not define theme dictionary '{themeKey}'.");
    }

    private static ResourceDictionary FindBrowseThemeDictionary()
    {
        foreach (var merged in Application.Current.Resources.MergedDictionaries)
        {
            if (merged.Source is { } uri &&
                uri.OriginalString.Replace('\\', '/').EndsWith("Themes/BrowseTheme.xaml", StringComparison.OrdinalIgnoreCase))
            {
                return merged;
            }
        }

        throw new InvalidOperationException("Themes/BrowseTheme.xaml is not merged into Application.Current.Resources.");
    }
}
