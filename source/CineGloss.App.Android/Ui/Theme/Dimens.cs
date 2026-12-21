using Android.Content;
using Android.Util;

namespace CineGloss.App.Android.Ui.Theme;

public static class Dimens
{
    public const float Zero = 0;
    public const float Hairline = 1;
    public const float Stroke = 2;
    public const float Space2 = 2;
    public const float Space3 = 3;
    public const float Space4 = 4;
    public const float Space6 = 6;
    public const float Space8 = 8;
    public const float Space10 = 10;
    public const float Space12 = 12;
    public const float Space14 = 14;
    public const float Space16 = 16;
    public const float Space18 = 18;
    public const float Space20 = 20;
    public const float Space22 = 22;
    public const float Space24 = 24;
    public const float Space28 = 28;
    public const float Space30 = 30;
    public const float Space32 = 32;
    public const float Space40 = 40;
    public const float Space48 = 48;
    public const float Space56 = 56;
    public const float Space64 = 64;
    public const float PillRadius = 999;
    public const float InputRadius = 9;
    public const float CardRadius = 12;
    public const float TagRadius = 5;
    public const float ListRadius = 14;
    public const float LargeRadius = 18;
    public const float PanelRadius = 20;
    public const float ControlRadius = 22;
    public const float SmallButtonHeight = 32;
    public const float ButtonHeight = 44;
    public const float SegmentedHeight = 38;
    public const float IconButtonSize = 48;
    public const float ToggleTrackWidth = 44;
    public const float ToggleTrackHeight = 24;
    public const float ToggleThumbSize = 18;
    public const float ToggleThumbInset = 3;
    public const float ToggleThumbShift = 20;
    public const float PhonePageMargin = 20;
    public const float TabletPageMargin = 40;
    public const float PhonePosterWidth = 112;
    public const float TabletPosterWidth = 150;
    public const float PosterAspectWidth = 2;
    public const float PosterAspectHeight = 3;
    public const float ContinueCardWidth = 200;
    public const float EpisodeThumbnailWidth = 136;
    public const float EpisodeCardWidth = 320;
    public const float SearchPanelWidth = 640;
    public const float DialogWidth = 520;
    public const float PhoneSidePanelWidth = 342;
    public const float TabletSidePanelWidth = 380;
    public const float SettingsColumnWidth = 300;
    public const float LookupCardWidth = 340;
    public const float LookupCardMaxHeightRatio = 0.56f;
    public const float TranslationSheetHeightRatio = 0.88f;
    public const float LandscapeVideoRatio = 16f / 9f;
    public const float WideCardRatio = 16f / 9f;
    public const float SkeletonMinimumHeight = 48;
    public const float StepDotSize = 24;
    public const float PageTitleSize = 34;
    public const float SectionTitleSize = 20;
    public const float DialogTitleSize = 22;
    public const float HeroTitlePhoneSize = 48;
    public const float HeroTitleTabletSize = 64;
    public const float TagHeight = 22;
    public const float SpinnerSize = 32;
    public const float StepIndicatorDotSize = 24;
    public const float EpisodeRowHeight = 104;
    public const float EpisodeCardCaptionHeight = 72;
    public const float SkeletonShimmerWidth = 120;
    public const float PopupMinWidth = 230;
    public const float GalleryOverlayHeight = 224;
    public const float PhoneHomeHeroHeight = 430;
    public const float TabletHomeHeroHeight = 470;
    public const float PhoneDetailHeroHeight = 300;
    public const float TabletPortraitDetailHeroHeight = 560;
    public const float TabletLandscapeDetailHeroHeight = 470;
    public const float TabletBreakpoint = 600;
    public const float RefreshDistance = 70;
    public const float SkeletonShimmerDuration = 1200;

    public static int Dp(Context context, float value) =>
        (int)MathF.Round(TypedValue.ApplyDimension(ComplexUnitType.Dip, value, context.Resources!.DisplayMetrics));

    public static int Sp(Context context, float value) =>
        (int)MathF.Round(TypedValue.ApplyDimension(ComplexUnitType.Sp, value, context.Resources!.DisplayMetrics));
}
