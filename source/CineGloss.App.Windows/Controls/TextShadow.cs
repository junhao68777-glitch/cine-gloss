using System.Numerics;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Windows.UI;

namespace CineGloss.App.Windows.Controls;

internal static class TextShadow
{
    /// <summary>Draws the black outline shadow of <paramref name="text"/> into <paramref name="host"/>; returns its visual.</summary>
    public static Visual Attach(TextBlock text, FrameworkElement host)
    {
        var compositor = ElementCompositionPreview.GetElementVisual(host).Compositor;
        var container = compositor.CreateContainerVisual();

        var first = CreateShadowSprite(compositor, text, Colors.Black, 1f, blurRadius: 4f, offsetY: 0f);
        var second = CreateShadowSprite(compositor, text, Colors.Black, 1f, blurRadius: 6f, offsetY: 2f);
        container.Children.InsertAtTop(second);
        container.Children.InsertAtTop(first);
        AttachSized(host, container, first, second);
        return container;
    }

    /// <summary>
    /// Draws an unreadable blurred copy of <paramref name="text"/> into <paramref name="host"/> (the text itself is hidden
    /// by the caller); returns its visual so the caller can fade it.
    /// </summary>
    public static Visual AttachBlur(TextBlock text, FrameworkElement host, Color color, float blurRadius)
    {
        var compositor = ElementCompositionPreview.GetElementVisual(host).Compositor;
        var sprite = CreateShadowSprite(compositor, text, color, 0.85f, blurRadius, offsetY: 0f);
        AttachSized(host, sprite, sprite);
        return sprite;
    }

    private static void AttachSized(FrameworkElement host, Visual root, params Visual[] visuals)
    {
        ElementCompositionPreview.SetElementChildVisual(host, root);

        void SyncSize()
        {
            var size = new Vector2((float)host.ActualWidth, (float)host.ActualHeight);
            root.Size = size;
            foreach (var visual in visuals)
                visual.Size = size;
        }

        host.SizeChanged += (_, _) => SyncSize();
        SyncSize();
    }

    private static SpriteVisual CreateShadowSprite(Compositor compositor, TextBlock text, Color color, float opacity, float blurRadius, float offsetY)
    {
        var shadow = compositor.CreateDropShadow();
        shadow.Color = color;
        shadow.Opacity = opacity;
        shadow.BlurRadius = blurRadius;
        shadow.Offset = new Vector3(0f, offsetY, 0f);
        shadow.Mask = text.GetAlphaMask();

        var sprite = compositor.CreateSpriteVisual();
        sprite.Shadow = shadow;
        return sprite;
    }
}
