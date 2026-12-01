using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace CineGloss.App.Windows.Themes;

/// <summary>Looks up the dark palette defined in Themes/Theme.xaml for views built in code.</summary>
internal static class Palette
{
    public static Brush Brush(string key)
    {
        if (Application.Current.Resources.TryGetValue(key, out var value) && value is Brush brush)
            return brush;

        throw new KeyNotFoundException($"Theme brush '{key}' was not found in Themes/Theme.xaml.");
    }

    public static Color Color(string key) => Brush(key) is SolidColorBrush solid
        ? solid.Color
        : throw new InvalidOperationException($"Theme brush '{key}' is not a SolidColorBrush.");
}
