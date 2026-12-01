using CineGloss.Core.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace CineGloss.App.Windows.Input;

internal static class FocusDriver
{
    private static readonly List<FlyoutBase> OpenFlyouts = [];
    public static Func<bool> IsGamepadInput { get; set; } = () => false;

    public static bool EnsureFocusIn(XamlRoot root, DependencyObject scope, Action placeFocus)
    {
        var focused = FocusManager.GetFocusedElement(root) as DependencyObject;
        if ((focused != scope && IsWithin(focused, scope)) || OpenDialog(root) is not null ||
            IsWithin(OpenFlyout(root)?.Target, scope) || IsWithin(OpenComboBox(focused), scope))
            return false;

        placeFocus();
        return true;
    }

    public static bool Move(XamlRoot root, InputDirection direction, DependencyObject scope, Action placeFocus)
    {
        if (EnsureFocusIn(root, scope, placeFocus))
            return true;

        var focused = FocusManager.GetFocusedElement(root) as DependencyObject;
        if (OpenComboBox(focused) is { } combo)
        {
            var index = ComboIndex(combo, focused);
            if (direction is InputDirection.Up or InputDirection.Down)
            {
                var next = index < 0 ? Math.Max(combo.SelectedIndex, 0) : index + (direction == InputDirection.Up ? -1 : 1);
                FocusComboItem(combo, next);
            }
            return true;
        }

        var focusDirection = direction switch
        {
            InputDirection.Left => FocusNavigationDirection.Left,
            InputDirection.Right => FocusNavigationDirection.Right,
            InputDirection.Up => FocusNavigationDirection.Up,
            InputDirection.Down => FocusNavigationDirection.Down,
            _ => FocusNavigationDirection.None
        };
        if (focusDirection == FocusNavigationDirection.None)
            return false;

        var searchRoot = (DependencyObject?)OpenDialog(root) ?? Ancestors(focused).FirstOrDefault(e => e is MenuFlyoutPresenter or FlyoutPresenter) ?? scope;
        var options = new FindNextElementOptions { SearchRoot = searchRoot };
        if (direction is InputDirection.Up or InputDirection.Down &&
            !LiesBeyond(focused, FocusManager.FindNextElement(focusDirection, options), direction == InputDirection.Down))
            return false;
        if (!FocusManager.TryMoveFocus(focusDirection, options))
            return false;

        if (FocusManager.GetFocusedElement(root) is Control { FocusState: not FocusState.Keyboard } control)
            control.Focus(FocusState.Keyboard);
        return true;
    }

    public static bool Confirm(XamlRoot root)
    {
        if (FocusManager.GetFocusedElement(root) is not FrameworkElement focused)
            return false;
        if (Ancestors(focused).OfType<IGamepadTarget>().Any(target => target.TryConfirm(focused)))
            return true;

        if (OpenComboBox(focused) is { } openCombo)
        {
            var index = ComboIndex(openCombo, focused);
            if (index >= 0)
                openCombo.SelectedIndex = index;
            CloseComboBox(openCombo);
            return true;
        }
        if (focused is ComboBox { IsEnabled: true } combo)
        {
            combo.IsDropDownOpen = true;
            FocusComboItem(combo, Math.Max(combo.SelectedIndex, 0));
            return true;
        }

        return Activate(focused);
    }

    internal static bool Activate(FrameworkElement target)
    {
        if (target is Control { IsEnabled: false })
            return false;
        var peer = FrameworkElementAutomationPeer.FromElement(target) ?? FrameworkElementAutomationPeer.CreatePeerForElement(target);
        switch (peer)
        {
            case IInvokeProvider invoke:
                invoke.Invoke();
                return true;
            case IToggleProvider toggle:
                toggle.Toggle();
                return true;
            case IExpandCollapseProvider expand:
                if (expand.ExpandCollapseState == ExpandCollapseState.Expanded)
                    expand.Collapse();
                else
                    expand.Expand();
                return true;
            case ISelectionItemProvider select:
                select.Select();
                return true;
            default:
                return false;
        }
    }

    public static bool More(XamlRoot root) =>
        FocusManager.GetFocusedElement(root) is DependencyObject focused &&
        Ancestors(focused).OfType<IGamepadTarget>().Any(target => target.TryMore(focused));

    public static bool ClosePopup(XamlRoot root)
    {
        if (OpenDialog(root) is { } dialog)
            dialog.Hide();
        else if (OpenFlyout(root) is { } flyout)
            flyout.Hide();
        else if (OpenComboBox(FocusManager.GetFocusedElement(root) as DependencyObject) is { } combo)
            CloseComboBox(combo);
        else
            return false;
        return true;
    }

    public static void Track(FlyoutBase flyout)
    {
        flyout.Opened += (_, _) =>
        {
            OpenFlyouts.Add(flyout);
            if (!IsGamepadInput())
                return;

            if (flyout is MenuFlyout menu)
            {
                var available = menu.Items.Where(item => item.IsEnabled && item.IsTabStop && item.Visibility == Visibility.Visible);
                var first = available.OfType<RadioMenuFlyoutItem>().FirstOrDefault(item => item.IsChecked) ?? available.FirstOrDefault();
                first?.Focus(FocusState.Keyboard);
            }
            else if (flyout is Flyout { Content: DependencyObject content })
                (FocusManager.FindFirstFocusableElement(content) as Control)?.Focus(FocusState.Keyboard);
        };
        flyout.Closed += (_, _) =>
        {
            OpenFlyouts.Remove(flyout);
            if (IsGamepadInput() && flyout.Target is Control { IsLoaded: true } target)
                target.Focus(FocusState.Keyboard);
        };
    }

    private static ContentDialog? OpenDialog(XamlRoot root) =>
        VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Select(popup => popup.Child).OfType<ContentDialog>().LastOrDefault();

    private static FlyoutBase? OpenFlyout(XamlRoot root) => OpenFlyouts.FindLast(flyout => flyout.XamlRoot == root);

    private static ComboBox? OpenComboBox(DependencyObject? focused)
    {
        var item = Ancestors(focused).OfType<ComboBoxItem>().FirstOrDefault();
        var combo = item is null
            ? Ancestors(focused).OfType<ComboBox>().FirstOrDefault()
            : ItemsControl.ItemsControlFromItemContainer(item) as ComboBox;
        return combo is { IsDropDownOpen: true } ? combo : null;
    }

    private static int ComboIndex(ComboBox combo, DependencyObject? focused) =>
        Ancestors(focused).OfType<ComboBoxItem>().FirstOrDefault() is { } item ? combo.IndexFromContainer(item) : -1;

    private static void FocusComboItem(ComboBox combo, int index)
    {
        if (index >= 0 && index < combo.Items.Count && combo.ContainerFromIndex(index) is ComboBoxItem item)
            item.Focus(FocusState.Keyboard);
    }

    private static void CloseComboBox(ComboBox combo)
    {
        combo.IsDropDownOpen = false;
        combo.Focus(FocusState.Keyboard);
    }

    private static bool IsWithin(DependencyObject? element, DependencyObject scope) => Ancestors(element).Contains(scope);

    /// <summary>
    /// A vertical move must land on a lower (or higher) row. XY search otherwise falls back to a card beside the
    /// focused one when nothing focusable lies below, and the content under the row could never be reached.
    /// </summary>
    private static bool LiesBeyond(DependencyObject? focused, DependencyObject? next, bool down)
    {
        if (next is null)
            return false;
        if (focused is not UIElement from || next is not UIElement to || from.XamlRoot is null || to.XamlRoot is null)
            return true;
        var rootElement = from.XamlRoot.Content;
        var a = from.TransformToVisual(rootElement).TransformBounds(new global::Windows.Foundation.Rect(0, 0, from.ActualSize.X, from.ActualSize.Y));
        var b = to.TransformToVisual(rootElement).TransformBounds(new global::Windows.Foundation.Rect(0, 0, to.ActualSize.X, to.ActualSize.Y));
        var fromCenter = a.Y + a.Height / 2;
        var toCenter = b.Y + b.Height / 2;
        return down ? toCenter > fromCenter + a.Height / 4 : toCenter < fromCenter - a.Height / 4;
    }

    /// <summary>
    /// Gamepad up or down with nothing focusable that way scrolls the page by about half a screen, so text-only
    /// sections (cast, facts, file details) can still be read (UX-NAV-09).
    /// </summary>
    public static bool ScrollFocusedPage(XamlRoot root, InputDirection direction)
    {
        if (direction is not (InputDirection.Up or InputDirection.Down))
            return false;
        var focused = FocusManager.GetFocusedElement(root) as DependencyObject;
        var viewer = Ancestors(focused).OfType<ScrollViewer>().FirstOrDefault(v => v.ScrollableHeight > 0);
        if (viewer is null)
            return false;
        var step = viewer.ViewportHeight * 0.5 * (direction == InputDirection.Down ? 1 : -1);
        var target = Math.Clamp(viewer.VerticalOffset + step, 0, viewer.ScrollableHeight);
        if (Math.Abs(target - viewer.VerticalOffset) < 1)
            return false;
        viewer.ChangeView(null, target, null);
        return true;
    }

    private static IEnumerable<DependencyObject> Ancestors(DependencyObject? element)
    {
        for (var current = element; current is not null; current = VisualTreeHelper.GetParent(current))
            yield return current;
    }
}
