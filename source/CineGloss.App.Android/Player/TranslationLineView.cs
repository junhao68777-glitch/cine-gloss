using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;

namespace CineGloss.App.Android.Player;

internal sealed class TranslationLineView : TextView
{
    public const string BlurredDescription = "译文已遮挡，点一下显示";

    private readonly float blurRadiusDp;
    private readonly bool baseOutlined;
    private bool blurred;

    public TranslationLineView(Context context, float blurRadiusDp, bool outlined) : base(context)
    {
        this.blurRadiusDp = blurRadiusDp;
        baseOutlined = outlined;
        SetIncludeFontPadding(false);
        SetLineSpacing(0, 1.25f);
    }

    public int? TranslationCueIndex { get; set; }

    public bool IsBlurred => blurred;

    public void SetTranslation(string text, bool isBlurred, bool isCurrent = true)
    {
        Text = text;
        blurred = isBlurred;
        if (baseOutlined && !isBlurred)
            SetShadowLayer(Dimens.Dp(Context!, 4), 0, Dimens.Dp(Context!, 1), Palette.Black);
        else
            SetShadowLayer(0, 0, 0, Color.Transparent);

        if (isBlurred)
        {
            var radiusPx = Math.Max(1f, Dimens.Dp(Context!, blurRadiusDp));
            SetRenderEffect(RenderEffect.CreateBlurEffect(radiusPx, radiusPx, Shader.TileMode.Clamp!));
            ContentDescription = BlurredDescription;
            ImportantForAccessibility = ImportantForAccessibility.Yes;
        }
        else
        {
            SetRenderEffect(null);
            ContentDescription = text;
            ImportantForAccessibility = isCurrent ? ImportantForAccessibility.Yes : ImportantForAccessibility.Auto;
        }
        Invalidate();
    }
}

internal sealed class RevealTranslationButton : FrameLayout
{
    public int? TranslationCueIndex { get; set; }

    public RevealTranslationButton(Context context) : base(context)
    {
        ContentDescription = "显示译文";
        ImportantForAccessibility = ImportantForAccessibility.Yes;
        var chip = ControlHelpers.Text(context, "译", TextRole.ButtonSmall);
        TextStyles.ApplyFont(chip, 12, 600);
        chip.SetTextColor(Palette.Translation);
        chip.Gravity = GravityFlags.Center;
        chip.Background = ControlHelpers.Shape(context, Palette.Frosted, 999);
        var size = Dimens.Dp(context, 26);
        AddView(chip, new LayoutParams(size, size, GravityFlags.Center));
        var touch = Dimens.Dp(context, 48);
        SetMinimumWidth(touch);
        SetMinimumHeight(touch);
    }
}
