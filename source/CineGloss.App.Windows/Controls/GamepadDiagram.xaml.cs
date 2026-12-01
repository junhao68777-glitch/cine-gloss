using CineGloss.App.Windows.Themes;
using CineGloss.Presentation.Settings;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace CineGloss.App.Windows.Controls;

/// <summary>
/// The read-only gamepad map of the player's watch state (UX-KEY-08, UX-KEY-09). The drawing scales with the width;
/// the callouts stay at readable pixel sizes (10.5–13px) and pointing at a callout or a button lights up both.
/// </summary>
public sealed partial class GamepadDiagram : UserControl
{
    private const double CanvasWidth = 960;
    private const double CanvasHeight = 420;

    /// <summary>Where each callout sits: side (L left column, R right column, T top), the anchor x and the center y.</summary>
    private static readonly Dictionary<string, (char Side, double X, double Y)> Places = new()
    {
        ["lt"] = ('L', 204, 72), ["lb"] = ('L', 204, 108), ["l3"] = ('L', 204, 181), ["du"] = ('L', 204, 225),
        ["dl"] = ('L', 204, 265), ["dd"] = ('L', 204, 305), ["dr"] = ('L', 204, 342),
        ["rt"] = ('R', 756, 72), ["rb"] = ('R', 756, 108), ["y"] = ('R', 756, 144), ["b"] = ('R', 756, 178),
        ["a"] = ('R', 756, 211), ["x"] = ('R', 756, 246), ["r3"] = ('R', 756, 290),
        ["view"] = ('L', 446, 40), ["menu"] = ('R', 514, 40)
    };

    private static readonly SolidColorBrush HotFill = new(ColorHelper.FromArgb(0x38, 0x5B, 0x8C, 0xFF));

    private readonly Dictionary<string, List<FrameworkElement>> parts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Callout> callouts = new(StringComparer.Ordinal);

    public GamepadDiagram()
    {
        InitializeComponent();
        Collect(Shapes);
        foreach (var item in KeyMapText.GamepadCallouts)
            AddCallout(item);
        foreach (var (id, list) in parts)
        {
            foreach (var part in list.Where(p => p is Shape && ((string)p.Tag).StartsWith("shape:", StringComparison.Ordinal)))
            {
                part.PointerEntered += (_, _) => Highlight(id, true);
                part.PointerExited += (_, _) => Highlight(id, false);
            }
        }
        SizeChanged += (_, e) => Layout(e.NewSize.Width);
    }

    private sealed record Callout(Border Box, Border Chip, TextBlock Key, TextBlock Action, IconView? Lock, char Side, double X, double Y);

    private void Collect(Panel panel)
    {
        foreach (var child in panel.Children)
        {
            if (child is FrameworkElement { Tag: string tag } element && tag.IndexOf(':') is var colon and > 0)
            {
                var id = tag[(colon + 1)..];
                if (!parts.TryGetValue(id, out var list))
                    parts[id] = list = [];
                list.Add(element);
            }
            if (child is Panel inner)
                Collect(inner);
        }
    }

    private void AddCallout(GamepadCallout item)
    {
        if (!Places.TryGetValue(item.Id, out var place))
            return;
        var locked = item.LockReason is not null;
        var key = new TextBlock { Text = item.Key, FontWeight = Microsoft.UI.Text.FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center,
            Foreground = locked ? Palette.Brush("CgFaintBrush") : new SolidColorBrush(ColorHelper.FromArgb(0xD9, 0xFF, 0xFF, 0xFF)) };
        var chip = new Border
        {
            Child = key,
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(ColorHelper.FromArgb(locked ? (byte)0x24 : (byte)0x4D, 0xFF, 0xFF, 0xFF)),
            VerticalAlignment = VerticalAlignment.Center
        };
        key.HorizontalAlignment = HorizontalAlignment.Center;
        var action = new TextBlock
        {
            Text = item.Action ?? "未分配",
            VerticalAlignment = VerticalAlignment.Center,
            FontWeight = item.Action is null ? Microsoft.UI.Text.FontWeights.Normal : Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = Palette.Brush(locked || item.Action is null ? "CgFaintBrush" : "CgTextBrush")
        };
        var lockIcon = locked ? new IconView { Kind = "lock", Size = 12, Foreground = Palette.Brush("CgFaintBrush"), VerticalAlignment = VerticalAlignment.Center } : null;

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        // Left-column callouts read toward the gamepad: the key box sits nearest the line.
        UIElement?[] order = place.Side == 'L' ? [lockIcon, action, chip] : [chip, action, lockIcon];
        foreach (var element in order.OfType<UIElement>())
            row.Children.Add(element);

        var box = new Border { Child = row, CornerRadius = new CornerRadius(9), Background = new SolidColorBrush(Colors.Transparent) };
        if (item.LockReason is { } reason)
            ToolTipService.SetToolTip(box, reason);
        AutomationProperties.SetName(box, $"{item.Key}：{item.Action ?? "未分配"}");
        box.PointerEntered += (_, _) => Highlight(item.Id, true);
        box.PointerExited += (_, _) => Highlight(item.Id, false);
        Callouts.Children.Add(box);
        callouts[item.Id] = new Callout(box, chip, key, action, lockIcon, place.Side, place.X, place.Y);
    }

    private void Layout(double width)
    {
        if (width <= 0)
            return;
        var height = width * CanvasHeight / CanvasWidth;
        Root.Height = height;
        // Callouts sit outside the drawing; at narrow widths shrink the text until the widest one fits the card.
        var font = Math.Clamp(width * 0.0185, 10.5, 13);
        while (PlaceCallouts(width, height, font) > 0 && font > 8.5)
            font -= 0.5;
    }

    /// <summary>Sizes and places every callout; returns how far the worst one sticks out of the card.</summary>
    private double PlaceCallouts(double width, double height, double font)
    {
        var k = font / 13;
        var overflow = 0.0;
        foreach (var c in callouts.Values)
        {
            c.Action.FontSize = font;
            c.Key.FontSize = Math.Min(10.5, font);
            c.Chip.MinWidth = 24 * k;
            c.Chip.Height = 20 * k;
            c.Chip.Padding = new Thickness(6 * k, 0, 6 * k, 0);
            ((StackPanel)c.Box.Child).Spacing = 7 * k;
            c.Box.Height = 28 * k;
            c.Box.Padding = new Thickness(9 * k, 0, 9 * k, 0);

            c.Box.Measure(new global::Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            var x = c.X / CanvasWidth * width;
            var left = c.Side == 'L' ? x - c.Box.DesiredSize.Width : x;
            Canvas.SetLeft(c.Box, left);
            Canvas.SetTop(c.Box, c.Y / CanvasHeight * height - c.Box.Height / 2);
            overflow = Math.Max(overflow, Math.Max(-left, left + c.Box.DesiredSize.Width - width));
        }
        return overflow;
    }

    private void Highlight(string id, bool on)
    {
        var accent = Palette.Brush("CgAccentBrush");
        if (parts.TryGetValue(id, out var list))
        {
            foreach (var part in list)
            {
                var kind = ((string)part.Tag)[..((string)part.Tag).IndexOf(':')];
                switch (kind, part)
                {
                    case ("shape", Shape shape):
                        shape.Fill = on ? HotFill : new SolidColorBrush(ColorHelper.FromArgb(0x09, 0xFF, 0xFF, 0xFF));
                        if (shape is not Rectangle)
                            shape.Stroke = on ? accent : new SolidColorBrush(ColorHelper.FromArgb(id == "home" ? (byte)0x3D : (byte)0x57, 0xFF, 0xFF, 0xFF));
                        break;
                    case ("gl", TextBlock glyph):
                        glyph.Foreground = on ? new SolidColorBrush(Colors.White) : new SolidColorBrush(ColorHelper.FromArgb(0x9E, 0xFF, 0xFF, 0xFF));
                        break;
                    case ("ln", Shape line):
                        line.Stroke = on ? accent : new SolidColorBrush(ColorHelper.FromArgb(0x29, 0xFF, 0xFF, 0xFF));
                        break;
                    case ("end", Shape dot):
                        dot.Fill = on ? accent : new SolidColorBrush(ColorHelper.FromArgb(0x59, 0xFF, 0xFF, 0xFF));
                        break;
                }
            }
        }
        if (callouts.TryGetValue(id, out var callout))
            callout.Box.Background = on ? Palette.Brush("CgFill1Brush") : new SolidColorBrush(Colors.Transparent);
    }
}
