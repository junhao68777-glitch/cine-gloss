using CineGloss.Core.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.UI.ViewManagement;

namespace CineGloss.App.Windows.Themes;

internal static class Motion
{
    private static readonly UISettings UiSettings = new();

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
