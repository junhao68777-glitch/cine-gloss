using Android.Graphics;
using Android.Util;
using Android.Views;
using Android.Widget;

namespace CineGloss.App.Android.Ui.Theme;

public enum TextRole
{
    Body,
    BodyStrong,
    Caption,
    Overline,
    Button,
    ButtonSmall,
    CardTitle,
    CardSubtitle,
    SectionTitle,
    PageTitle,
    DialogTitle,
    HeroTitle,
    Translation,
    Error,
}

public static class TextStyles
{
    private readonly record struct Definition(float Size, int Weight, float LineHeight, Color Color);

    public static void Apply(TextView view, TextRole role)
    {
        var definition = Get(role);
        view.SetTextSize(ComplexUnitType.Sp, definition.Size);
        view.SetTextColor(definition.Color);
        view.Typeface = Fonts.ForWeight(view.Context!, definition.Weight);
        view.SetLineSpacing(Dimens.Dp(view.Context!, 0), definition.LineHeight);
    }

    private static Definition Get(TextRole role) => role switch
    {
        TextRole.Body => new(14, 400, 1.5f, Palette.Text),
        TextRole.BodyStrong => new(14, 600, 1.5f, Palette.Text),
        TextRole.Caption => new(12, 400, 1.4f, Palette.SecondaryText),
        TextRole.Overline => new(12, 700, 1.4f, Palette.FaintText),
        TextRole.Button => new(14, 600, 1.2f, Palette.Text),
        TextRole.ButtonSmall => new(13, 600, 1.2f, Palette.Text),
        TextRole.CardTitle => new(14, 600, 1.4f, Palette.Text),
        TextRole.CardSubtitle => new(12, 400, 1.4f, Palette.SecondaryText),
        TextRole.SectionTitle => new(20, 700, 1.25f, Palette.Text),
        TextRole.PageTitle => new(34, 800, 1.15f, Palette.Text),
        TextRole.DialogTitle => new(22, 600, 1.25f, Palette.Text),
        TextRole.HeroTitle => new(48, 800, 1.05f, Palette.Text),
        TextRole.Translation => new(17, 500, 1.5f, Palette.Translation),
        TextRole.Error => new(12, 500, 1.4f, Palette.DangerText),
        _ => throw new ArgumentOutOfRangeException(nameof(role)),
    };
}
