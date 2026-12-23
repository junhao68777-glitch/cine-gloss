using CineGloss.Core.Abstractions;

namespace CineGloss.App.Android.Player;

internal static class SubtitleSizes
{
    public static (float Original, float Translation) Landscape(bool tablet, SubtitleTextSize size) =>
        tablet
            ? size switch
            {
                SubtitleTextSize.Small => (26, 21),
                SubtitleTextSize.Large => (36, 30),
                SubtitleTextSize.ExtraLarge => (42, 35),
                _ => (30, 25)
            }
            : size switch
            {
                SubtitleTextSize.Small => (19, 15),
                SubtitleTextSize.Large => (26, 22),
                SubtitleTextSize.ExtraLarge => (31, 25),
                _ => (22, 18)
            };

    public static (float Original, float Translation) ListCurrent(SubtitleTextSize size) => size switch
    {
        SubtitleTextSize.Small => (18, 14),
        SubtitleTextSize.Large => (25, 20),
        SubtitleTextSize.ExtraLarge => (29, 24),
        _ => (21, 17)
    };

    public static (float Original, float Translation) ListOther(SubtitleTextSize size) => size switch
    {
        SubtitleTextSize.Small => (14, 12),
        SubtitleTextSize.Large => (19, 17),
        SubtitleTextSize.ExtraLarge => (22, 20),
        _ => (16, 14)
    };

    public static float BottomOffset(bool tablet, SubtitleBottomOffset offset) =>
        tablet
            ? offset switch
            {
                SubtitleBottomOffset.Higher => 72,
                SubtitleBottomOffset.Highest => 108,
                _ => 48
            }
            : offset switch
            {
                SubtitleBottomOffset.Higher => 40,
                SubtitleBottomOffset.Highest => 64,
                _ => 22
            };
}
