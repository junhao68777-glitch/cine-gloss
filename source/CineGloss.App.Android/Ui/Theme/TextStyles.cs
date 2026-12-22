using Android.Graphics;
using Android.Util;
using Android.Widget;

namespace CineGloss.App.Android.Ui.Theme;

public enum TextRole
{
    Body, BodyStrong, Caption, Overline, Button, ButtonSmall, CardTitle, CardSubtitle,
    SectionTitle, PageTitle, DialogTitle, HeroTitle, DetailTitle, SettingsTitle,
    PosterCaption, PosterPlaceholder, FaintCaption, Badge, Score, Meta, Overview,
    NavLabel, TopNavLabel, Brand, HeroMeta, EpisodeTitle, Count, SettingsGroupTitle,
    SettingsGroupName, SettingsPaneTitle, SettingsSubTitle, ServerName, ServerStatus, AboutName, ConnectTitle, Input, Error, Translation,
}

public static class TextStyles
{
    private readonly record struct Definition(float Size, int Weight, float LineHeight, Color Color);

    public static void Apply(TextView view, TextRole role, bool tablet = false)
    {
        var definition = Get(role, tablet);
        ApplyFont(view, definition.Size, definition.Weight);
        view.SetIncludeFontPadding(false);
        view.SetTextColor(definition.Color);
        view.SetLineSpacing(0, 1f);
        view.SetLineSpacing(Dimens.Sp(view.Context!, definition.Size * definition.LineHeight) - view.LineHeight, 1f);
    }

    internal static void ApplyFont(TextView view, float size, int weight)
    {
        view.SetTextSize(ComplexUnitType.Sp, size);
        view.Typeface = Fonts.ForWeight(view.Context!, weight);
    }

    private static Definition Get(TextRole role, bool tablet) => role switch
    {
        TextRole.Body => new(14, 400, 1.5f, Palette.Text),
        TextRole.BodyStrong => new(14, 600, 1.5f, Palette.Text),
        TextRole.Caption => new(12, 400, 1.4f, Palette.SecondaryText),
        TextRole.Overline => new(12, 700, 1.4f, Palette.FaintText),
        TextRole.Button => new(14, 600, 1.2f, Palette.Text),
        TextRole.ButtonSmall => new(13, 600, 1.2f, Palette.Text),
        TextRole.CardTitle => new(14, 700, 1.3f, Palette.White),
        TextRole.CardSubtitle => new(12, 400, 1.5f, Palette.SecondaryText),
        TextRole.SectionTitle => new(18, 700, 1.25f, Palette.Text),
        TextRole.PageTitle => new(tablet ? 34 : 28, 800, 1.15f, Palette.Text),
        TextRole.DialogTitle => new(22, 700, 1.25f, Palette.Text),
        TextRole.HeroTitle => new(tablet ? 60 : 36, 800, 1.05f, Palette.Text),
        TextRole.DetailTitle => new(tablet ? 48 : 30, 800, 1.15f, Palette.Text),
        TextRole.SettingsTitle => new(30, 800, 1.15f, Palette.Text),
        TextRole.PosterCaption => new(13, 700, 1.35f, Palette.Text),
        TextRole.PosterPlaceholder => new(15, 800, 1.15f, Palette.Text),
        TextRole.FaintCaption => new(12, 400, 1.5f, Palette.FaintText),
        TextRole.Badge => new(11, 600, 1.2f, Palette.Text),
        TextRole.Score => new(11, 700, 1.2f, Palette.Text),
        TextRole.Meta => new(13, 400, 1.6f, Palette.SecondaryText),
        TextRole.Overview => new(14, 400, 1.7f, Palette.SecondaryText),
        TextRole.NavLabel => new(11, 600, 1.2f, Palette.FaintText),
        TextRole.TopNavLabel => new(15, 600, 1.2f, Palette.SecondaryText),
        TextRole.Brand => new(16, 700, 1.2f, Palette.Text),
        TextRole.HeroMeta => new(14, 400, 1.5f, Palette.SecondaryText),
        TextRole.EpisodeTitle => new(14, 700, 1.3f, Palette.Text),
        TextRole.Count => new(12, 600, 1.2f, Palette.SecondaryText),
        TextRole.SettingsGroupTitle => new(14, 400, 1.4f, Palette.Text),
        TextRole.SettingsGroupName => new(15, 600, 1.4f, Palette.Text),
        TextRole.SettingsSubTitle => new(20, 700, 1.25f, Palette.Text),
        TextRole.ConnectTitle => new(19, 700, 1.25f, Palette.Text),
        TextRole.ServerStatus => new(13, 400, 1.7f, Palette.SecondaryText),
        TextRole.SettingsPaneTitle => new(22, 700, 1.25f, Palette.Text),
        TextRole.ServerName => new(15, 700, 1.35f, Palette.Text),
        TextRole.AboutName => new(18, 700, 1.25f, Palette.Text),
        TextRole.Input => new(15, 400, 1.4f, Palette.Text),
        TextRole.Translation => new(17, 500, 1.5f, Palette.Translation),
        TextRole.Error => new(13, 400, 1.5f, Palette.DangerText),
        _ => throw new ArgumentOutOfRangeException(nameof(role)),
    };
}
