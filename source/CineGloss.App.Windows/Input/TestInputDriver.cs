using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.System;

namespace CineGloss.App.Windows.Input;

/// <summary>
/// Runs test input commands on the UI thread without real input. Keys go to the page's <see cref="IKeyHandler"/>
/// first, then to the focused element (Tab, arrows, Enter, Space, Esc); clicks hit-test the visual tree and use
/// the same automation actions as the gamepad's confirm. Coordinates are pixels from the window's top-left
/// corner, as in a window screenshot.
/// </summary>
/// <remarks>
/// Commands: <c>key [Ctrl+]Name</c>, <c>type text</c>, <c>move x y</c>, <c>click x y</c>, <c>leave</c>,
/// <c>state</c>. Replies start with <c>ok</c> or <c>error</c>.
/// </remarks>
internal sealed class TestInputDriver(Frame frame, GamepadInput gamepad)
{
    public string Execute(string line)
    {
        var text = line.TrimStart();
        var space = text.IndexOf(' ');
        var verb = (space < 0 ? text : text[..space]).ToLowerInvariant();
        var rest = space < 0 ? "" : text[(space + 1)..];
        if (frame.XamlRoot is not { } root)
            return "error the window has no content yet";

        return verb switch
        {
            "key" => Key(root, rest.Trim()),
            "type" => Type(root, rest),
            "move" => Move(root, rest),
            "click" => Click(root, rest),
            "leave" => Leave(),
            "state" => State(root),
            _ => $"error unknown command: {verb}"
        };
    }

    private string Key(XamlRoot root, string spec)
    {
        var control = spec.StartsWith("Ctrl+", StringComparison.OrdinalIgnoreCase);
        var name = control ? spec[5..] : spec;
        if (ParseKey(name) is not { } key)
            return $"error unsupported key: {spec}";

        gamepad.MarkOtherInput();
        if (frame.Content is IKeyHandler page && page.HandleKey(key, control))
            return "ok page";
        if (control)
            return "ok unhandled";

        var focused = FocusManager.GetFocusedElement(root);
        if (focused is TextBox box && key == VirtualKey.Space)
        {
            Insert(box, " ");
            return "ok typed";
        }
        if (focused is TextBox && key is not (VirtualKey.Escape or VirtualKey.Tab))
            return "ok unhandled (text box keys other than Space, Tab and Esc are not emulated)";

        var handled = key switch
        {
            VirtualKey.Escape => FocusDriver.ClosePopup(root),
            VirtualKey.Tab => MoveFocus(root, FocusNavigationDirection.Next),
            VirtualKey.Enter or VirtualKey.Space => FocusDriver.Confirm(root),
            VirtualKey.Left => MoveFocus(root, FocusNavigationDirection.Left),
            VirtualKey.Right => MoveFocus(root, FocusNavigationDirection.Right),
            VirtualKey.Up => MoveFocus(root, FocusNavigationDirection.Up),
            VirtualKey.Down => MoveFocus(root, FocusNavigationDirection.Down),
            _ => false
        };
        return handled ? "ok focus" : "ok unhandled";
    }

    private static VirtualKey? ParseKey(string name)
    {
        if (name.Length == 1 && char.IsAsciiDigit(name[0]))
            return VirtualKey.Number0 + (name[0] - '0');
        if (name.Length == 0 || !char.IsAsciiLetter(name[0]))
            return null;
        return Enum.TryParse<VirtualKey>(name, ignoreCase: true, out var key) ? key : null;
    }

    private static string Type(XamlRoot root, string text)
    {
        if (FocusManager.GetFocusedElement(root) is not TextBox box)
            return "error the focused element is not a text box";
        Insert(box, text);
        return "ok typed";
    }

    private static void Insert(TextBox box, string text)
    {
        var start = box.SelectionStart;
        box.SelectedText = text;
        box.Select(start + text.Length, 0);
    }

    private static bool MoveFocus(XamlRoot root, FocusNavigationDirection direction)
    {
        var options = new FindNextElementOptions { SearchRoot = TopPopups(root).Select(p => p.Child).FirstOrDefault() ?? root.Content };
        if (!FocusManager.TryMoveFocus(direction, options))
            return false;
        if (FocusManager.GetFocusedElement(root) is Control { FocusState: not FocusState.Keyboard } control)
            control.Focus(FocusState.Keyboard);
        return true;
    }

    private string Move(XamlRoot root, string args)
    {
        if (ParsePoint(root, args) is not { } point)
            return "error expected: move <x> <y> inside the window";
        gamepad.MarkOtherInput();
        if (frame.Content is not ITestPointerHandler page)
            return "ok (this page does not react to pointer movement)";
        page.TestPointerAt(point, pressed: false);
        return "ok";
    }

    private string Leave()
    {
        (frame.Content as ITestPointerHandler)?.TestPointerLeft();
        return "ok";
    }

    private string Click(XamlRoot root, string args)
    {
        if (ParsePoint(root, args) is not { } point)
            return "error expected: click <x> <y> inside the window";
        gamepad.MarkOtherInput();

        var popups = TopPopups(root).ToList();
        foreach (var popup in popups)
        {
            if (TopHit(point, popup.Child) is { } hit)
                return ClickElement(root, hit);
        }
        if (popups.Any(p => p.Child is ContentDialog))
            return "ok target=none (outside the open dialog)";
        // A click outside an open flyout only dismisses it.
        if (popups.Count > 0 && FocusDriver.ClosePopup(root))
            return "ok popup-closed";

        (frame.Content as ITestPointerHandler)?.TestPointerAt(point, pressed: true);
        return TopHit(point, root.Content) is { } top ? ClickElement(root, top) : "ok target=none";
    }

    /// <summary>Clicks the nearest activatable element at or above the topmost hit, like a real click would.</summary>
    private static string ClickElement(XamlRoot root, UIElement top)
    {
        for (var current = (DependencyObject?)top; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is not FrameworkElement element)
                continue;
            if (element is Control { IsEnabled: false })
                return $"ok target={Describe(element)} disabled";
            if (FocusDriver.CanActivate(element))
            {
                if (element is Control control)
                    control.Focus(FocusState.Pointer);
                var confirmed = ReferenceEquals(FocusManager.GetFocusedElement(root), element) && FocusDriver.Confirm(root);
                if (!confirmed && !FocusDriver.Activate(element))
                    return $"ok target={Describe(element)} not-activated";
                return $"ok clicked {Describe(element)}";
            }
            if (element is Control { IsTabStop: true } focusable && focusable.Focus(FocusState.Pointer))
                return $"ok focused {Describe(focusable)}";
        }
        return $"ok target=none top={Describe(top)}";
    }

    private static UIElement? TopHit(Point point, UIElement subtree) =>
        VisualTreeHelper.FindElementsInHostCoordinates(point, subtree).FirstOrDefault();

    /// <summary>Open popups that take input (tooltips excluded), most recently opened first.</summary>
    private static IEnumerable<Popup> TopPopups(XamlRoot root) =>
        VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Where(p => p.Child is not null and not ToolTip).Reverse();

    private string State(XamlRoot root)
    {
        var focused = FocusManager.GetFocusedElement(root) as DependencyObject;
        var popups = TopPopups(root).Count();
        return FormattableString.Invariant(
            $"ok page={frame.Content?.GetType().Name ?? "none"} focus={Describe(focused)} popups={popups} scale={root.RasterizationScale}");
    }

    /// <summary>Converts window pixels to device-independent pixels, or null when outside the window.</summary>
    private static Point? ParsePoint(XamlRoot root, string args)
    {
        var parts = args.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 ||
            !double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ||
            !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y))
            return null;
        var scale = root.RasterizationScale;
        var point = new Point(x / scale, y / scale);
        return point.X >= 0 && point.Y >= 0 && point.X < root.Size.Width && point.Y < root.Size.Height ? point : null;
    }

    private static string Describe(DependencyObject? element)
    {
        if (element is null)
            return "none";
        var type = element.GetType().Name;
        if (element is FrameworkElement fe)
        {
            var name = AutomationProperties.GetName(fe);
            if (!string.IsNullOrWhiteSpace(name))
                return $"{type}(\"{name}\")";
            if (!string.IsNullOrEmpty(fe.Name))
                return $"{type}#{fe.Name}";
        }
        return type;
    }
}
