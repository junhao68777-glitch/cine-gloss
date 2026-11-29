using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace CineGloss.App.Windows.Input;

internal static class FocusVisuals
{
    public static void Attach()
    {
        var outer = new SolidColorBrush(Colors.Black);
        var inner = new SolidColorBrush(Colors.White);
        FocusManager.GotFocus += (_, args) =>
        {
            if (args.NewFocusedElement is not FrameworkElement element)
                return;

            element.FocusVisualPrimaryBrush = outer;
            element.FocusVisualSecondaryBrush = inner;
            element.FocusVisualPrimaryThickness = new Thickness(2);
            element.FocusVisualSecondaryThickness = new Thickness(2);
        };
    }
}
