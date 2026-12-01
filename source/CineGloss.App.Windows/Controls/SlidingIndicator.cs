using CineGloss.App.Windows.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Foundation;

namespace CineGloss.App.Windows.Controls;

/// <summary>
/// The selection pill shared by the top navigation, segmented controls and the settings group list (UX-VIS-20):
/// it slides and resizes from the old item to the new one instead of reappearing.
/// </summary>
internal sealed class SlidingIndicator
{
    private static readonly TimeSpan SlideDuration = TimeSpan.FromMilliseconds(420);
    private static readonly TimeSpan FadeDuration = TimeSpan.FromMilliseconds(200);

    private readonly Border pill;
    private readonly FrameworkElement space;
    private readonly TranslateTransform offset = new();
    private FrameworkElement? target;
    private Storyboard? running;
    private Storyboard? fading;
    private bool shown;

    /// <param name="pill">The pill; it must sit in a Canvas whose origin matches <paramref name="space"/>.</param>
    public SlidingIndicator(Border pill, FrameworkElement space)
    {
        this.pill = pill;
        this.space = space;
        pill.RenderTransform = offset;
        pill.Opacity = 0;
        pill.IsHitTestVisible = false;
        space.SizeChanged += (_, _) => Snap();
    }

    public FrameworkElement? Target => target;

    /// <summary>Moves the pill to <paramref name="next"/>; null fades it out. The first placement never slides.</summary>
    public void MoveTo(FrameworkElement? next, bool animate = true)
    {
        if (target is not null)
            target.SizeChanged -= OnTargetSizeChanged;
        target = next;
        if (next is not null)
            next.SizeChanged += OnTargetSizeChanged;

        if (next is null)
        {
            Fade(0, animate);
            shown = false;
            return;
        }

        if (!next.IsLoaded || next.ActualWidth <= 0)
        {
            next.Loaded += OnTargetLoaded;
            return;
        }

        var rect = Bounds(next);
        if (!shown || !animate || Motion.IsReduced)
        {
            Place(rect);
            Fade(1, animate: false);
            shown = true;
            return;
        }

        Slide(rect);
    }

    private void OnTargetLoaded(object sender, RoutedEventArgs e)
    {
        var element = (FrameworkElement)sender;
        element.Loaded -= OnTargetLoaded;
        if (ReferenceEquals(element, target))
            MoveTo(element, animate: false);
    }

    private void OnTargetSizeChanged(object sender, SizeChangedEventArgs e) => Snap();

    private void Snap()
    {
        if (target is { IsLoaded: true } current && shown && running is null)
            Place(Bounds(current));
    }

    private Rect Bounds(FrameworkElement element) =>
        element.TransformToVisual(space).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));

    private void Place(Rect rect)
    {
        running?.Stop();
        running = null;
        offset.X = rect.X;
        offset.Y = rect.Y;
        pill.Width = rect.Width;
        pill.Height = rect.Height;
    }

    private void Slide(Rect rect)
    {
        var from = new Rect(offset.X, offset.Y, double.IsNaN(pill.Width) ? rect.Width : pill.Width,
            double.IsNaN(pill.Height) ? rect.Height : pill.Height);
        running?.Stop();
        Place(from);
        var board = new Storyboard();
        board.Children.Add(Animate(offset, "X", rect.X, false));
        board.Children.Add(Animate(offset, "Y", rect.Y, false));
        board.Children.Add(Animate(pill, "Width", rect.Width, true));
        board.Children.Add(Animate(pill, "Height", rect.Height, true));
        board.Completed += (_, _) =>
        {
            if (!ReferenceEquals(running, board))
                return;
            Place(rect);
        };
        running = board;
        board.Begin();
    }

    private static DoubleAnimationUsingKeyFrames Animate(DependencyObject target, string property, double to, bool dependent)
    {
        var animation = new DoubleAnimationUsingKeyFrames { EnableDependentAnimation = dependent };
        animation.KeyFrames.Add(new SplineDoubleKeyFrame
        {
            KeyTime = KeyTime.FromTimeSpan(SlideDuration),
            Value = to,
            KeySpline = new KeySpline { ControlPoint1 = new Point(0.3, 0.75), ControlPoint2 = new Point(0.2, 1) }
        });
        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, property);
        return animation;
    }

    private void Fade(double to, bool animate)
    {
        fading?.Stop();
        fading = null;
        if (!animate || Motion.IsReduced)
        {
            pill.Opacity = to;
            return;
        }
        var from = pill.Opacity;
        pill.Opacity = to;
        var board = new Storyboard();
        var animation = new DoubleAnimation { From = from, To = to, Duration = FadeDuration };
        Storyboard.SetTarget(animation, pill);
        Storyboard.SetTargetProperty(animation, "Opacity");
        board.Children.Add(animation);
        fading = board;
        board.Begin();
    }
}
