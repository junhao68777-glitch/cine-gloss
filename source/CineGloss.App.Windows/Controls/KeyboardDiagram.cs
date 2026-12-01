using CineGloss.App.Windows.Themes;
using CineGloss.Core.Input;
using CineGloss.Presentation.Settings;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace CineGloss.App.Windows.Controls;

/// <summary>
/// The read-only keyboard map (UX-KEY-11): function row, main block and arrows. Keys with a player shortcut light up
/// with the key name above and a short action name below; Esc is dashed because it is fixed.
/// </summary>
public sealed partial class KeyboardDiagram : UserControl
{
    private const double Unit = 40;

    /// <summary>Key id (an <see cref="InputKey"/> name where the key can carry a shortcut), label, x and y in key units, width.</summary>
    private static readonly IReadOnlyList<(string Id, string Label, double X, double Y, double W)> Keys = BuildKeys();

    public KeyboardDiagram()
    {
        var canvas = new Canvas { Width = 740, Height = 260 };
        foreach (var key in Keys)
            canvas.Children.Add(Draw(key));
        Content = new Viewbox { Child = canvas, Stretch = Stretch.Uniform };
        IsTabStop = false;
        AutomationProperties.SetName(this, "键盘快捷键示意图");
    }

    private static Grid Draw((string Id, string Label, double X, double Y, double W) key)
    {
        var action = Enum.TryParse<InputKey>(key.Id, out var inputKey) ? KeyMapText.KeyboardShortLabel(inputKey) : null;
        var bound = action is not null;
        var width = key.W * Unit - 4;
        var cell = new Grid { Width = width, Height = Unit - 4 };
        Canvas.SetLeft(cell, key.X * Unit + 2);
        Canvas.SetTop(cell, key.Y * Unit + 2);

        var frame = new Rectangle
        {
            RadiusX = 6,
            RadiusY = 6,
            StrokeThickness = 1,
            Fill = new SolidColorBrush(ColorHelper.FromArgb(bound ? (byte)0x17 : (byte)0x08, 0xFF, 0xFF, 0xFF)),
            Stroke = new SolidColorBrush(ColorHelper.FromArgb(bound ? (byte)0x6B : (byte)0x1F, 0xFF, 0xFF, 0xFF))
        };
        if (key.Id == nameof(InputKey.Escape))
            frame.StrokeDashArray = [3, 3];
        cell.Children.Add(frame);

        var label = new TextBlock
        {
            Text = key.Label,
            FontSize = 10,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = bound ? VerticalAlignment.Top : VerticalAlignment.Center,
            Margin = new Thickness(0, bound ? 3 : 0, 0, 0),
            Foreground = new SolidColorBrush(ColorHelper.FromArgb(bound ? (byte)0xB3 : (byte)0x52, 0xFF, 0xFF, 0xFF))
        };
        cell.Children.Add(label);
        if (bound)
        {
            cell.Children.Add(new TextBlock
            {
                Text = action,
                FontSize = 10,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 4),
                Foreground = Palette.Brush("CgTextBrush"),
                TextTrimming = TextTrimming.Clip
            });
        }
        return cell;
    }

    private static List<(string, string, double, double, double)> BuildKeys()
    {
        var keys = new List<(string, string, double, double, double)>();
        void Row(double y, double x, params (string Id, string Label, double W)[] list)
        {
            foreach (var (id, label, w) in list)
            {
                if (id.Length > 0)
                    keys.Add((id, label, x, y, w));
                x += w;
            }
        }
        static (string, string, double) K(string id, string label, double w = 1) => (id, label, w);
        static (string, string, double) Gap(double w) => (string.Empty, string.Empty, w);
        static (string, string, double)[] Letters(string letters) => letters.Select(c => K(c.ToString(), c.ToString())).ToArray();

        Row(0, 0, [K("Escape", "Esc"), Gap(1), K("F1", "F1"), K("F2", "F2"), K("F3", "F3"), K("F4", "F4"), Gap(0.5),
            K("F5", "F5"), K("F6", "F6"), K("F7", "F7"), K("F8", "F8"), Gap(0.5), K("F9", "F9"), K("F10", "F10"), K("F11", "F11"), K("F12", "F12")]);
        Row(1.5, 0, [K("Backquote", "`"), .. "1234567890".Select(d => K("D" + d, d.ToString())), K("Minus", "-"), K("Equal", "="), K("Backspace", "⌫", 2)]);
        Row(2.5, 0, [K("Tab", "Tab", 1.5), .. Letters("QWERTYUIOP"), K("BracketLeft", "["), K("BracketRight", "]"), K("Backslash", "\\", 1.5)]);
        Row(3.5, 0, [K("CapsLock", "Caps", 1.75), .. Letters("ASDFGHJKL"), K("Semicolon", ";"), K("Quote", "'"), K("Enter", "Enter", 2.25)]);
        Row(4.5, 0, [K("ShiftLeft", "Shift", 2.25), .. Letters("ZXCVBNM"), K("Comma", ","), K("Period", "."), K("Slash", "/"), K("ShiftRight", "Shift", 2.75)]);
        Row(5.5, 0, [K("ControlLeft", "Ctrl", 1.25), K("MetaLeft", "Win", 1.25), K("AltLeft", "Alt", 1.25), K("Space", "空格", 6.25),
            K("AltRight", "Alt", 1.25), K("MetaRight", "Win", 1.25), K("ContextMenu", "☰", 1.25), K("ControlRight", "Ctrl", 1.25)]);
        Row(4.5, 16.5, [K("Up", "↑")]);
        Row(5.5, 15.5, [K("Left", "←"), K("Down", "↓"), K("Right", "→")]);
        return keys;
    }
}
