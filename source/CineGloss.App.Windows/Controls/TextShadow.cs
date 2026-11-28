using System.Numerics;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;

namespace CineGloss.App.Windows.Controls;

internal static class TextShadow
{
    public static void Attach(TextBlock text, FrameworkElement host)
    {
        var compositor = ElementCompositionPreview.GetElementVisual(host).Compositor;
        var container = compositor.CreateContainerVisual();

        var first = CreateShadowSprite(compositor, text, blurRadius: 4f, offsetY: 0f);
        var second = CreateShadowSprite(compositor, text, blurRadius: 6f, offsetY: 2f);
        container.Children.InsertAtTop(second);
        container.Children.InsertAtTop(first);

        ElementCompositionPreview.SetElementChildVisual(host, container);

        void SyncSize()
        {
            var size = new Vector2((float)host.ActualWidth, (float)host.ActualHeight);
            container.Size = size;
            first.Size = size;
            second.Size = size;
        }

        host.SizeChanged += (_, _) => SyncSize();
        SyncSize();
    }

    private static SpriteVisual CreateShadowSprite(Compositor compositor, TextBlock text, float blurRadius, float offsetY)
    {
        var shadow = compositor.CreateDropShadow();
        shadow.Color = Colors.Black;
        shadow.Opacity = 1f;
        shadow.BlurRadius = blurRadius;
        shadow.Offset = new Vector3(0f, offsetY, 0f);
        shadow.Mask = text.GetAlphaMask();

        var sprite = compositor.CreateSpriteVisual();
        sprite.Shadow = shadow;
        return sprite;
    }
}
