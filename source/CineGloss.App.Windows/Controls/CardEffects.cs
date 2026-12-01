using System.Numerics;
using CineGloss.App.Windows.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace CineGloss.App.Windows.Controls;

/// <summary>
/// Hover and keyboard-focus effects shared by poster and wide cards (UX-VIS-04): the picture grows to 105% with a
/// deeper shadow, a diagonal sheen sweeps left to right, posters lean up to 3.5° toward the pointer, and keyboard or
/// gamepad focus adds a white ring 4px out that grows with the picture (UX-VIS-03). Reduced motion keeps only the
/// ring and the shadow (UX-VIS-11).
/// </summary>
internal sealed class CardEffects
{
    private const float LiftScale = 1.05f;
    private const float RestDepth = 12;
    private const float LiftDepth = 40;
    /// <summary>Degrees per unit of pointer offset from the centre (-0.5..0.5), so the edges reach 3.5°.</summary>
    private const double TiltPerUnit = 7;
    private const double Perspective = 700;
    private static readonly TimeSpan Grow = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan SheenSweep = TimeSpan.FromMilliseconds(700);
    private static readonly TimeSpan SheenFade = TimeSpan.FromMilliseconds(350);

    private readonly Button button;
    private readonly FrameworkElement host;
    private readonly FrameworkElement art;
    private readonly FrameworkElement sheen;
    private readonly UIElement ring;
    private readonly bool tilts;
    private readonly TranslateTransform sheenShift = new();
    private Storyboard? sheenBoard;
    private bool hovered;
    private bool keyboardFocused;
    private bool active;
    private Vector2 tilt;
    private Vector2 tiltTarget;
    private bool tiltRunning;

    /// <param name="host">Grows and leans; holds <paramref name="art"/> and <paramref name="ring"/>.</param>
    /// <param name="art">The rounded picture; casts the shadow and clips the sheen.</param>
    public CardEffects(Button button, FrameworkElement host, FrameworkElement art, FrameworkElement sheen, UIElement ring, bool tilts)
    {
        this.button = button;
        this.host = host;
        this.art = art;
        this.sheen = sheen;
        this.ring = ring;
        this.tilts = tilts;

        art.Shadow = new ThemeShadow();
        art.Translation = new Vector3(0, 0, RestDepth);
        sheen.RenderTransform = sheenShift;
        sheen.Opacity = 0;
        sheen.IsHitTestVisible = false;
        ring.Opacity = 0;
        ring.IsHitTestVisible = false;

        host.SizeChanged += (_, e) =>
        {
            host.CenterPoint = new Vector3((float)e.NewSize.Width / 2, (float)e.NewSize.Height / 2, 0);
            ApplyTilt();
        };
        button.PointerEntered += (_, e) => { hovered = true; Aim(e); Update(); };
        button.PointerMoved += (_, e) => Aim(e);
        button.PointerExited += (_, _) => Leave();
        button.PointerCanceled += (_, _) => Leave();
        button.GotFocus += (_, _) => { keyboardFocused = button.FocusState == FocusState.Keyboard; Update(); };
        button.LostFocus += (_, _) => { keyboardFocused = false; Update(); };
        button.Unloaded += (_, _) => StopTilt();
    }

    private void Leave()
    {
        hovered = false;
        tiltTarget = Vector2.Zero;
        StartTilt();
        Update();
    }

    private void Update()
    {
        ring.Opacity = keyboardFocused ? 1 : 0;
        var next = hovered || keyboardFocused;
        var reduced = Motion.IsReduced;
        host.ScaleTransition = reduced ? null : new Vector3Transition { Duration = Grow };
        art.TranslationTransition = reduced ? null : new Vector3Transition { Duration = Grow };
        art.Translation = new Vector3(0, 0, next ? LiftDepth : RestDepth);
        host.Scale = next && !reduced ? new Vector3(LiftScale, LiftScale, 1) : Vector3.One;
        if (next == active)
            return;
        active = next;
        Sweep(next && !reduced);
    }

    /// <summary>The sheen fades in while sliding from 40% left to 40% right, and fades out on leave.</summary>
    private void Sweep(bool show)
    {
        sheenBoard?.Stop();
        var width = sheen.ActualWidth;
        var board = new Storyboard();
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var fade = new DoubleAnimation { To = show ? 1 : 0, Duration = SheenFade };
        Storyboard.SetTarget(fade, sheen);
        Storyboard.SetTargetProperty(fade, "Opacity");
        board.Children.Add(fade);
        if (show)
        {
            var slide = new DoubleAnimation { From = -0.4 * width, To = 0.4 * width, Duration = SheenSweep, EasingFunction = ease };
            Storyboard.SetTarget(slide, sheenShift);
            Storyboard.SetTargetProperty(slide, "X");
            board.Children.Add(slide);
        }
        sheenBoard = board;
        board.Begin();
    }

    private void Aim(PointerRoutedEventArgs e)
    {
        if (!tilts || !hovered || Motion.IsReduced || host.ActualWidth <= 0 || host.ActualHeight <= 0)
            return;
        var point = e.GetCurrentPoint(host).Position;
        tiltTarget = new Vector2(
            (float)Math.Clamp(point.X / host.ActualWidth - 0.5, -0.5, 0.5),
            (float)Math.Clamp(point.Y / host.ActualHeight - 0.5, -0.5, 0.5));
        StartTilt();
    }

    /// <summary>Eases the lean toward the pointer frame by frame, so entering at an edge does not snap.</summary>
    private void StartTilt()
    {
        if (tiltRunning || tilt == tiltTarget)
            return;
        tiltRunning = true;
        CompositionTarget.Rendering += OnRendering;
    }

    private void StopTilt()
    {
        if (!tiltRunning)
            return;
        tiltRunning = false;
        CompositionTarget.Rendering -= OnRendering;
    }

    private void OnRendering(object? sender, object e)
    {
        if (Motion.IsReduced)
            tiltTarget = Vector2.Zero;
        tilt = Vector2.Lerp(tilt, tiltTarget, 0.22f);
        if (Vector2.DistanceSquared(tilt, tiltTarget) < 1e-6f)
        {
            tilt = tiltTarget;
            StopTilt();
        }
        ApplyTilt();
    }

    /// <summary>
    /// Leans the flat picture with a perspective of 700px, like CSS rotateY/rotateX: the side under the pointer
    /// recedes. Depth from the children's own Translation (the shadow) passes through without perspective, so the
    /// lean never changes the card's size.
    /// </summary>
    private void ApplyTilt()
    {
        if (tilt == Vector2.Zero)
        {
            if (host.TransformMatrix != Matrix4x4.Identity)
                host.TransformMatrix = Matrix4x4.Identity;
            return;
        }
        var ay = tilt.X * TiltPerUnit * Math.PI / 180;
        var ax = -tilt.Y * TiltPerUnit * Math.PI / 180;
        var lean = Matrix4x4.Identity;
        lean.M11 = (float)Math.Cos(ay);
        lean.M14 = (float)(Math.Sin(ay) / Perspective);
        lean.M22 = (float)Math.Cos(ax);
        lean.M24 = (float)(-Math.Sin(ax) / Perspective);
        var cx = (float)host.ActualWidth / 2;
        var cy = (float)host.ActualHeight / 2;
        host.TransformMatrix = Matrix4x4.CreateTranslation(-cx, -cy, 0) * lean * Matrix4x4.CreateTranslation(cx, cy, 0);
    }
}
