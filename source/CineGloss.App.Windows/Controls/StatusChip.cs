using CineGloss.App.Windows.Themes;
using CineGloss.Presentation.Library;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;

namespace CineGloss.App.Windows.Controls;

/// <summary>
/// Translation status on cards and the home image (UX-VIS-05): a dark glass capsule, 22px high, with a coloured
/// dot and 11px text. The blue "翻译中" dot blinks unless motion is reduced. Hidden when there is no status.
/// </summary>
internal sealed partial class StatusChip : UserControl
{
    private readonly Ellipse dot = new() { Width = 6, Height = 6, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock text = new()
    {
        FontSize = 11,
        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        Foreground = new SolidColorBrush(Colors.White),
        VerticalAlignment = VerticalAlignment.Center
    };
    private Storyboard? blink;
    private StatusTag? tag;

    public StatusChip()
    {
        IsHitTestVisible = false;
        Visibility = Visibility.Collapsed;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(dot);
        row.Children.Add(text);
        Content = new Border
        {
            Height = 22,
            Padding = new Thickness(8, 0, 8, 0),
            CornerRadius = new CornerRadius(11),
            Background = Palette.Brush("CgBadgeBrush"),
            Child = row
        };
        Loaded += (_, _) => Blink();
        Unloaded += (_, _) => StopBlink();
    }

    public StatusTag? Status
    {
        get => tag;
        set
        {
            tag = value;
            if (value is null || value.Tone == StatusTone.None)
            {
                Visibility = Visibility.Collapsed;
                StopBlink();
                return;
            }
            text.Text = value.Text;
            dot.Fill = Palette.Brush(value.Tone switch
            {
                StatusTone.Success => "CgSuccessBrush",
                StatusTone.Warning => "CgWarningBrush",
                _ => "CgAccentBrush"
            });
            Visibility = Visibility.Visible;
            Blink();
        }
    }

    private void Blink()
    {
        var on = tag?.Tone == StatusTone.Accent && IsLoaded && !Motion.IsReduced;
        if (on == blink is not null)
            return;
        StopBlink();
        if (!on)
            return;
        var animation = new DoubleAnimation
        {
            From = 1,
            To = 0.3,
            Duration = TimeSpan.FromMilliseconds(600),
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        Storyboard.SetTarget(animation, dot);
        Storyboard.SetTargetProperty(animation, "Opacity");
        blink = new Storyboard();
        blink.Children.Add(animation);
        blink.Begin();
    }

    private void StopBlink()
    {
        blink?.Stop();
        blink = null;
        dot.Opacity = 1;
    }
}
