using Android.Content;
using Android.Graphics;
using Android.Graphics.Fonts;

namespace CineGloss.App.Android.Ui.Theme;

public static class Fonts
{
    private static readonly object Gate = new();
    private static readonly Dictionary<int, Typeface> Typefaces = [];
    private static readonly int[] SupportedWeights = [400, 500, 600, 700, 800];

    public static Typeface ForWeight(Context context, int weight)
    {
        var supportedWeight = SupportedWeights.OrderBy(candidate => Math.Abs(candidate - weight)).First();
        lock (Gate)
        {
            if (Typefaces.TryGetValue(supportedWeight, out var cached))
                return cached;

            using var font = new Font.Builder(context.Assets!, "fonts/InterVariable.ttf")
                .SetFontVariationSettings($"'wght' {supportedWeight}")
                .SetWeight(supportedWeight)
                .Build();
            using var family = new FontFamily.Builder(font).Build();
            using var style = new FontStyle(supportedWeight, FontSlant.Upright);
            var typeface = new Typeface.CustomFallbackBuilder(family)
                .SetSystemFallback("sans-serif")
                .SetStyle(style)
                .Build();
            Typefaces.Add(supportedWeight, typeface);
            return typeface;
        }
    }
}
