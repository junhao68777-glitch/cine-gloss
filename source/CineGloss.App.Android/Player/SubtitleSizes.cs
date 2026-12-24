using CineGloss.Core.Abstractions;

namespace CineGloss.App.Android.Player;

internal static class SubtitleSizes
{
    public static (float Original, float Translation) Landscape(bool tablet, SubtitleTextSize original, SubtitleTextSize translation) =>
        (LandscapeOriginal(tablet, original), LandscapeTranslation(tablet, translation));

    private static float LandscapeOriginal(bool tablet, SubtitleTextSize size) =>
        tablet
            ? size switch
            {
                SubtitleTextSize.Small => 26,
                SubtitleTextSize.Large => 36,
                SubtitleTextSize.ExtraLarge => 42,
                _ => 30
            }
            : size switch
            {
                SubtitleTextSize.Small => 19,
                SubtitleTextSize.Large => 26,
                SubtitleTextSize.ExtraLarge => 31,
                _ => 22
            };

    private static float LandscapeTranslation(bool tablet, SubtitleTextSize size) =>
        tablet
            ? size switch
            {
                SubtitleTextSize.Small => 21,
                SubtitleTextSize.Large => 30,
                SubtitleTextSize.ExtraLarge => 35,
                _ => 25
            }
            : size switch
            {
                SubtitleTextSize.Small => 15,
                SubtitleTextSize.Large => 22,
                SubtitleTextSize.ExtraLarge => 25,
                _ => 18
            };

    public static (float Original, float Translation) ListCurrent(SubtitleTextSize original, SubtitleTextSize translation) =>
        (ListCurrentOriginal(original), ListCurrentTranslation(translation));

    private static float ListCurrentOriginal(SubtitleTextSize size) => size switch
    {
        SubtitleTextSize.Small => 18,
        SubtitleTextSize.Large => 25,
        SubtitleTextSize.ExtraLarge => 29,
        _ => 21
    };

    private static float ListCurrentTranslation(SubtitleTextSize size) => size switch
    {
        SubtitleTextSize.Small => 14,
        SubtitleTextSize.Large => 20,
        SubtitleTextSize.ExtraLarge => 24,
        _ => 17
    };

    public static (float Original, float Translation) ListOther(SubtitleTextSize original, SubtitleTextSize translation) =>
        (ListOtherOriginal(original), ListOtherTranslation(translation));

    private static float ListOtherOriginal(SubtitleTextSize size) => size switch
    {
        SubtitleTextSize.Small => 14,
        SubtitleTextSize.Large => 19,
        SubtitleTextSize.ExtraLarge => 22,
        _ => 16
    };

    private static float ListOtherTranslation(SubtitleTextSize size) => size switch
    {
        SubtitleTextSize.Small => 12,
        SubtitleTextSize.Large => 17,
        SubtitleTextSize.ExtraLarge => 20,
        _ => 14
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
