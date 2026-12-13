using CineGloss.App.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace CineGloss.App.Windows.Pages;

/// <summary>
/// Keys and pointer points from the test input pipe (<see cref="TestInputDriver"/>). Pointer points take the same
/// path as real pointer events; entering the control bar or the lookup card is worked out by hit-testing.
/// </summary>
public sealed partial class PlayerPage : IKeyHandler, ITestPointerHandler
{
    private bool testPointerOverControls;
    private bool testPointerOverCard;

    void ITestPointerHandler.TestPointerAt(Point inWindow, bool pressed)
    {
        Point inRoot;
        try
        {
            inRoot = XamlRoot.Content.TransformToVisual(PlayerRoot).TransformPoint(inWindow);
        }
        catch (ArgumentException)
        {
            return;
        }
        if (inRoot.X < 0 || inRoot.Y < 0 || inRoot.X >= PlayerRoot.ActualWidth || inRoot.Y >= PlayerRoot.ActualHeight)
        {
            ((ITestPointerHandler)this).TestPointerLeft();
            return;
        }

        var top = VisualTreeHelper.FindElementsInHostCoordinates(inWindow, PlayerRoot).FirstOrDefault();
        SetTestPointerOver(ref testPointerOverControls, IsWithin(top, Controls), over => viewModel?.SetPointerOverControls(over));
        SetTestPointerOver(ref testPointerOverCard, IsWithin(top, CardView), over => viewModel?.Lookup?.PointerOverCard(over));
        HandlePointerAt(inRoot, pressed);
    }

    void ITestPointerHandler.TestPointerLeft()
    {
        SetTestPointerOver(ref testPointerOverControls, false, over => viewModel?.SetPointerOverControls(over));
        SetTestPointerOver(ref testPointerOverCard, false, over => viewModel?.Lookup?.PointerOverCard(over));
        PointerLeftRoot();
    }

    private static void SetTestPointerOver(ref bool state, bool over, Action<bool> changed)
    {
        if (state == over)
            return;
        state = over;
        changed(over);
    }

    private static bool IsWithin(DependencyObject? element, DependencyObject scope)
    {
        for (var current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current == scope)
                return true;
        }
        return false;
    }
}
