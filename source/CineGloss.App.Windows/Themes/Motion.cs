using CineGloss.Core.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.UI.ViewManagement;

namespace CineGloss.App.Windows.Themes;

/// <summary>Motion tiers (UX-VIS-07) and the reduced-motion switch (UX-VIS-11).</summary>
internal static class Motion
{
    private static readonly UISettings UiSettings = new();

    public static readonly TimeSpan Fast = TimeSpan.FromMilliseconds(150);
    public static readonly TimeSpan Standard = TimeSpan.FromMilliseconds(250);
    public static readonly TimeSpan Slide = TimeSpan.FromMilliseconds(420);

    public static bool IsReduced
    {
        get
        {
            if (!UiSettings.AnimationsEnabled)
                return true;
            if (Application.Current is App { Services: { } services })
                return services.Provider.GetRequiredService<ISettingsStore>().Current.Appearance.ReduceMotion;
            return false;
        }
    }

    public static bool Navigate(Frame frame, Type page, object? parameter = null) =>
        IsReduced
            ? frame.Navigate(page, parameter, new SuppressNavigationTransitionInfo())
            : frame.Navigate(page, parameter);

    public static void GoBack(Frame frame)
    {
        if (IsReduced)
            frame.GoBack(new SuppressNavigationTransitionInfo());
        else
            frame.GoBack();
    }
}
