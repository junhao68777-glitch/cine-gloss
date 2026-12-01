using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using CineGloss.App.Windows.Themes;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace CineGloss.App.Windows.Controls;

/// <summary>
/// Draws an <see cref="IconData"/> icon in the current Foreground and plays its one-shot hover motion
/// (UX-VIS-21). Motion is skipped when reduced motion is on (UX-VIS-11).
/// </summary>
public sealed partial class IconView : UserControl
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
        nameof(Kind), typeof(string), typeof(IconView), new PropertyMetadata(null, (d, _) => ((IconView)d).Build()));

    public static readonly DependencyProperty SizeProperty = DependencyProperty.Register(
        nameof(Size), typeof(double), typeof(IconView), new PropertyMetadata(20.0, (d, _) => ((IconView)d).ApplySize()));

    private readonly Canvas canvas = new() { Width = 24, Height = 24 };
    private readonly Viewbox viewbox = new();
    private readonly Dictionary<string, FrameworkElement> parts = new(StringComparer.Ordinal);

    public IconView()
    {
        viewbox.Child = canvas;
        Content = viewbox;
        IsTabStop = false;
        IsHitTestVisible = false;
        ApplySize();
    }

    public string? Kind
    {
        get => (string?)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public double Size
    {
        get => (double)GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    /// <summary>Plays the icon's hover motion once; icons without motion ignore it.</summary>
    public void PlayEnter()
    {
        if (Motion.IsReduced)
            return;

        switch (Kind)
        {
            case "sliders":
                Slide("k1", -6); Slide("k2", 6); Slide("k3", -5);
                break;
            case "film":
                Keys("sp", "Translation.Y", 0.5, (0, 0), (0.45, 4), (0.46, -4), (1, 0));
                break;
            case "cc":
                Fade("c1", 0); Fade("c2", 0.12);
                break;
            case "book":
                Keys("bk", "RotationAngleInDegrees", 0.6, (0, 0), (0.3, -12), (0.65, 6), (1, 0));
                break;
            case "sparkle":
                Keys("spk", "RotationAngleInDegrees", 0.6, true, (0, 0), (0.5, 60), (1, 90));
                break;
            case "folder":
                Keys("fd", "Translation.Y", 0.5, (0, 0), (0.35, -3), (0.7, 1), (1, 0));
                Keys("fd", "Scale.Y", 0.5, (0, 1), (0.35, 1.06), (0.7, 0.95), (1, 1));
                break;
            case "gamepad":
                Keys("pad", "RotationAngleInDegrees", 0.5, (0, 0), (0.2, -12), (0.45, 10), (0.7, -5), (1, 0));
                break;
            case "db":
                Keys("lid", "Translation.Y", 0.55, (0, 0), (0.4, -3.5), (1, 0));
                break;
            case "about":
                Keys("idot", "Translation.Y", 0.55, (0, -5), (0.6, 1), (1, 0));
                Keys("idot", "Opacity", 0.55, (0, 0), (0.6, 1), (1, 1));
                break;
        }
    }

    /// <summary>Returns parts that stay moved while hovered (the slider knobs).</summary>
    public void PlayLeave()
    {
        if (Kind != "sliders")
            return;
        Slide("k1", 0); Slide("k2", 0); Slide("k3", 0);
    }

    private void ApplySize()
    {
        viewbox.Width = Size;
        viewbox.Height = Size;
    }

    private void Build()
    {
        canvas.Children.Clear();
        parts.Clear();
        if (Kind is null || !IconData.Markup.TryGetValue(Kind, out var markup))
            return;

        Panel target = canvas;
        string? groupClass = null;
        foreach (Match tag in TagRegex().Matches(markup))
        {
            var name = tag.Groups["name"].Value;
            if (tag.Groups["close"].Success)
            {
                if (groupClass is not null)
                    parts[groupClass] = target;
                target = canvas;
                groupClass = null;
                continue;
            }

            var attrs = AttrRegex().Matches(tag.Groups["attrs"].Value)
                .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value, StringComparer.Ordinal);
            if (name == "g")
            {
                var group = new Canvas { Width = 24, Height = 24 };
                canvas.Children.Add(group);
                target = group;
                groupClass = attrs.GetValueOrDefault("class");
                continue;
            }

            var path = new Microsoft.UI.Xaml.Shapes.Path
            {
                Data = ToGeometry(name, attrs),
                StrokeThickness = 1.9,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
            };
            if (attrs.GetValueOrDefault("stroke") != "0")
                path.SetBinding(Shape.StrokeProperty, new Binding { Source = this, Path = new PropertyPath(nameof(Foreground)) });
            if (attrs.GetValueOrDefault("fill") == "1")
                path.SetBinding(Shape.FillProperty, new Binding { Source = this, Path = new PropertyPath(nameof(Foreground)) });
            if (attrs.TryGetValue("opacity", out var opacity))
                path.Opacity = Number(opacity);
            target.Children.Add(path);
            if (attrs.TryGetValue("class", out var cls))
                parts[cls] = path;
        }
    }

    private static Geometry ToGeometry(string name, Dictionary<string, string> a)
    {
        var data = name switch
        {
            "path" => a["d"],
            "circle" => Ellipse(Number(a["cx"]), Number(a["cy"]), Number(a["r"]), Number(a["r"])),
            "ellipse" => Ellipse(Number(a["cx"]), Number(a["cy"]), Number(a["rx"]), Number(a["ry"])),
            "rect" => RoundedRect(Number(a["x"]), Number(a["y"]), Number(a["width"]), Number(a["height"]),
                a.TryGetValue("rx", out var rx) ? Number(rx) : 0),
            _ => throw new FormatException($"Unsupported icon element <{name}>.")
        };
        return (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), data);
    }

    private static string Ellipse(double cx, double cy, double rx, double ry) => string.Create(CultureInfo.InvariantCulture,
        $"M{cx - rx},{cy} A{rx},{ry} 0 1 0 {cx + rx},{cy} A{rx},{ry} 0 1 0 {cx - rx},{cy} Z");

    private static string RoundedRect(double x, double y, double w, double h, double r)
    {
        if (r <= 0)
            return string.Create(CultureInfo.InvariantCulture, $"M{x},{y} H{x + w} V{y + h} H{x} Z");
        return string.Create(CultureInfo.InvariantCulture,
            $"M{x + r},{y} H{x + w - r} A{r},{r} 0 0 1 {x + w},{y + r} V{y + h - r} A{r},{r} 0 0 1 {x + w - r},{y + h} " +
            $"H{x + r} A{r},{r} 0 0 1 {x},{y + h - r} V{y + r} A{r},{r} 0 0 1 {x + r},{y} Z");
    }

    private static double Number(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

    private Visual? PartVisual(string part, bool bottomOrigin = false)
    {
        if (!parts.TryGetValue(part, out var element))
            return null;

        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var bounds = Bounds(element);
        visual.CenterPoint = new Vector3(
            (float)(bounds.X + bounds.Width / 2),
            (float)(bottomOrigin ? bounds.Y + bounds.Height : bounds.Y + bounds.Height / 2), 0);
        return visual;
    }

    private static Rect Bounds(FrameworkElement element)
    {
        if (element is Microsoft.UI.Xaml.Shapes.Path { Data: { } data })
            return data.Bounds;

        Rect? union = null;
        if (element is Panel panel)
        {
            foreach (var child in panel.Children.OfType<Microsoft.UI.Xaml.Shapes.Path>())
            {
                var b = child.Data.Bounds;
                if (union is { } u)
                {
                    u.Union(b);
                    union = u;
                }
                else
                {
                    union = b;
                }
            }
        }
        return union ?? new Rect(0, 0, 24, 24);
    }

    private void Slide(string part, float x)
    {
        if (PartVisual(part) is not { } visual)
            return;
        var compositor = visual.Compositor;
        var animation = compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(1, x, compositor.CreateCubicBezierEasingFunction(new Vector2(0.3f, 0.75f), new Vector2(0.2f, 1f)));
        animation.Duration = TimeSpan.FromMilliseconds(450);
        visual.StartAnimation("Translation.X", animation);
    }

    private void Fade(string part, double delay)
    {
        if (PartVisual(part) is not { } visual)
            return;
        var compositor = visual.Compositor;
        var opacity = compositor.CreateScalarKeyFrameAnimation();
        opacity.InsertKeyFrame(0, 0);
        opacity.InsertKeyFrame(1, 1);
        opacity.Duration = TimeSpan.FromMilliseconds(550);
        opacity.DelayTime = TimeSpan.FromSeconds(delay);
        opacity.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        var shift = compositor.CreateScalarKeyFrameAnimation();
        shift.InsertKeyFrame(0, -2);
        shift.InsertKeyFrame(1, 0);
        shift.Duration = opacity.Duration;
        shift.DelayTime = opacity.DelayTime;
        shift.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        visual.StartAnimation("Opacity", opacity);
        visual.StartAnimation("Translation.X", shift);
    }

    private void Keys(string part, string property, double seconds, params (double At, double Value)[] frames) =>
        Keys(part, property, seconds, false, frames);

    private void Keys(string part, string property, double seconds, bool reset, params (double At, double Value)[] frames)
    {
        if (PartVisual(part, bottomOrigin: part == "bk") is not { } visual)
            return;
        var compositor = visual.Compositor;
        var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.2f, 0.8f), new Vector2(0.2f, 1f));
        var animation = compositor.CreateScalarKeyFrameAnimation();
        foreach (var (at, value) in frames)
            animation.InsertKeyFrame((float)at, (float)value, ease);
        animation.Duration = TimeSpan.FromSeconds(seconds);
        if (reset)
        {
            // Sparkle ends at 90°, which looks identical to 0°; snap back so the next hover starts clean.
            var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            visual.StartAnimation(property, animation);
            batch.End();
            batch.Completed += (_, _) => visual.RotationAngleInDegrees = 0;
            return;
        }
        visual.StartAnimation(property, animation);
    }

    [GeneratedRegex("""<(?:(?<close>/)(?<name>g)|(?<name>path|circle|ellipse|rect|g)(?<attrs>[^>]*?))/?>""")]
    private static partial Regex TagRegex();

    [GeneratedRegex("""([a-z]+)="([^"]*)" """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex AttrRegex();
}
