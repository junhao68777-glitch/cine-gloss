using CineGloss.Presentation.Player.Subtitles;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace CineGloss.App.Windows.Controls;

/// <summary>
/// The cue strip: one rounded bar per subtitle cue around the playback position, with a fixed centre line marking now.
/// Bars are reused between updates so redrawing every frame allocates nothing once the strip has warmed up.
/// </summary>
public sealed class CueStripView : Canvas
{
    private const double StripHeight = 13;
    private const double BarHeight = 5;
    private static readonly SolidColorBrush NormalBrush = new(Color.FromArgb(0x38, 0xFF, 0xFF, 0xFF));
    private static readonly SolidColorBrush CurrentBrush = new(Color.FromArgb(0xD9, 0xFF, 0xFF, 0xFF));
    private static readonly SolidColorBrush HoverBrush = new(Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF));

    private readonly List<Border> bars = [];
    private readonly Border centreLine;
    private IReadOnlyList<CueStripSegment> segments = [];
    private double? pointerX;

    public CueStripView()
    {
        Height = StripHeight;
        Background = new SolidColorBrush(Colors.Transparent);
        centreLine = new Border { Width = 2, Height = StripHeight, Background = new SolidColorBrush(Colors.White), IsHitTestVisible = false };
        Children.Add(centreLine);
        PointerMoved += (_, e) => { pointerX = e.GetCurrentPoint(this).Position.X; Redraw(); };
        PointerExited += (_, _) => { pointerX = null; Redraw(); };
        PointerPressed += OnPressed;
        SizeChanged += (_, _) => Redraw();
    }

    public event Action<int>? CueClicked;

    public void Update(IReadOnlyList<CueStripSegment> next)
    {
        segments = next;
        Redraw();
    }

    private void Redraw()
    {
        var width = ActualWidth;
        while (bars.Count < segments.Count)
        {
            var bar = new Border { Height = BarHeight, CornerRadius = new CornerRadius(BarHeight / 2), IsHitTestVisible = false };
            SetTop(bar, (StripHeight - BarHeight) / 2);
            bars.Add(bar);
            Children.Insert(0, bar);
        }

        var hovered = pointerX is { } x ? IndexAt(x) : null;
        for (var i = 0; i < bars.Count; i++)
        {
            var bar = bars[i];
            if (i >= segments.Count || width <= 0)
            {
                bar.Visibility = Visibility.Collapsed;
                continue;
            }
            var segment = segments[i];
            bar.Visibility = Visibility.Visible;
            bar.Width = Math.Max(2, (segment.End - segment.Start) * width);
            SetLeft(bar, segment.Start * width);
            bar.Background = segment.IsCurrent ? CurrentBrush : i == hovered ? HoverBrush : NormalBrush;
        }
        SetLeft(centreLine, width / 2 - 1);
    }

    private int? IndexAt(double x)
    {
        if (ActualWidth <= 0)
            return null;
        var fraction = x / ActualWidth;
        for (var i = 0; i < segments.Count; i++)
        {
            if (fraction >= segments[i].Start && fraction <= segments[i].End)
                return i;
        }
        return null;
    }

    private void OnPressed(object sender, PointerRoutedEventArgs e)
    {
        if (IndexAt(e.GetCurrentPoint(this).Position.X) is { } index)
        {
            CueClicked?.Invoke(segments[index].CueIndex);
            e.Handled = true;
        }
    }
}
