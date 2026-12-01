using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace CineGloss.App.Windows.Input;

/// <summary>Keyboard and gamepad focus is a 2px white outline 3px outside the element (UX-VIS-03).</summary>
internal static class FocusVisuals
{
    public static void Attach()
    {
        var outline = new SolidColorBrush(Colors.White);
        var none = new SolidColorBrush(Colors.Transparent);
        FocusManager.GotFocus += (_, args) =>
        {
            if (args.NewFocusedElement is not FrameworkElement element)
                return;

            element.FocusVisualPrimaryBrush = outline;
            element.FocusVisualSecondaryBrush = none;
            element.FocusVisualPrimaryThickness = new Thickness(2);
            element.FocusVisualSecondaryThickness = new Thickness(0);
            if (element.FocusVisualMargin == default)
                element.FocusVisualMargin = new Thickness(-3);
        };
    }
}
