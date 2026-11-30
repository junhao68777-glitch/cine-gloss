using CineGloss.Core.Abstractions;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Player.Subtitles;

namespace CineGloss.Presentation.Tests.Player;

public sealed class SubtitleLinePresenterTests
{
    private static readonly Cue Sample = new(0, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), "<i>Hi</i> there", null);

    [Fact]
    public void Original_mode_shows_words_only()
    {
        var line = SubtitleLinePresenter.Present(Sample, SubtitleDisplayMode.Original, null, false);
        Assert.Equal(["Hi", " ", "there"], line.Words!.Select(w => w.Text).ToArray());
        Assert.Null(line.Translation);
        Assert.Null(line.StatusText);
        Assert.False(line.ShowFallbackTag);
    }

    [Fact]
    public void Bilingual_untranslated_shows_status()
    {
        var line = SubtitleLinePresenter.Present(Sample, SubtitleDisplayMode.Bilingual, null, false);
        Assert.Equal(["Hi", " ", "there"], line.Words!.Select(w => w.Text).ToArray());
        Assert.Equal("未翻译", line.StatusText);
        Assert.Null(line.Translation);
    }

    [Fact]
    public void Bilingual_translating_shows_progress_status()
    {
        var line = SubtitleLinePresenter.Present(Sample, SubtitleDisplayMode.Bilingual, null, true);
        Assert.Equal("翻译中…", line.StatusText);
    }

    [Fact]
    public void Bilingual_with_translation_shows_both()
    {
        var line = SubtitleLinePresenter.Present(Sample, SubtitleDisplayMode.Bilingual, "你好", false);
        Assert.Equal("你好", line.Translation);
        Assert.False(line.TranslationUsesOriginalSize);
        Assert.Null(line.StatusText);
    }

    [Fact]
    public void Translation_mode_with_translation_uses_original_size()
    {
        var line = SubtitleLinePresenter.Present(Sample, SubtitleDisplayMode.Translation, "你好", false);
        Assert.Null(line.Words);
        Assert.Equal("你好", line.Translation);
        Assert.True(line.TranslationUsesOriginalSize);
    }

    [Fact]
    public void Translation_mode_without_translation_falls_back_to_original_with_tag()
    {
        var line = SubtitleLinePresenter.Present(Sample, SubtitleDisplayMode.Translation, null, false);
        Assert.Equal(["Hi", " ", "there"], line.Words!.Select(w => w.Text).ToArray());
        Assert.True(line.ShowFallbackTag);
        Assert.Null(line.StatusText);
    }

    [Fact]
    public void Original_with_reveal_shows_translation_below()
    {
        var line = SubtitleLinePresenter.Present(Sample, SubtitleDisplayMode.Original, "你好", false, revealed: true);
        Assert.Equal(["Hi", " ", "there"], line.Words!.Select(w => w.Text).ToArray());
        Assert.Equal("你好", line.Translation);
        Assert.False(line.TranslationUsesOriginalSize);
        Assert.Null(line.StatusText);
    }

    [Fact]
    public void Original_with_reveal_untranslated_shows_status()
    {
        var untranslated = SubtitleLinePresenter.Present(Sample, SubtitleDisplayMode.Original, null, false, revealed: true);
        Assert.Equal("未翻译", untranslated.StatusText);
        Assert.Null(untranslated.Translation);

        var translating = SubtitleLinePresenter.Present(Sample, SubtitleDisplayMode.Original, null, true, revealed: true);
        Assert.Equal("翻译中…", translating.StatusText);
    }

    [Fact]
    public void Original_words_have_no_line_break_for_single_speaker()
    {
        var cue = new Cue(1, TimeSpan.Zero, TimeSpan.FromSeconds(2), "People used to bet against me\nwhen I fought in the pits.", null);
        var line = SubtitleLinePresenter.Present(cue, SubtitleDisplayMode.Original, null, false);
        Assert.DoesNotContain(line.Words!, w => w.Kind == TextSegmentKind.LineBreak);
    }

    [Fact]
    public void Dialogue_keeps_one_line_break()
    {
        var cue = new Cue(1, TimeSpan.Zero, TimeSpan.FromSeconds(2), "-The way ahead\nis clear.\n-We ride.", null);
        var line = SubtitleLinePresenter.Present(cue, SubtitleDisplayMode.Original, null, false);
        Assert.Single(line.Words!, w => w.Kind == TextSegmentKind.LineBreak);
    }

    [Fact]
    public void Translation_lines_are_joined()
    {
        var line = SubtitleLinePresenter.Present(Sample, SubtitleDisplayMode.Bilingual, "第一行\n第二行", false);
        Assert.Equal("第一行第二行", line.Translation);
    }

    private static SubtitleLine PresentBlur(SubtitleDisplayMode mode, string? translation, bool revealed = false, bool isTranslating = false) =>
        SubtitleLinePresenter.Present(Sample, mode, translation, isTranslating, revealed, OriginalModeTranslation.Blur);

    [Fact]
    public void Blur_style_blurs_translated_line_in_original_mode()
    {
        var line = PresentBlur(SubtitleDisplayMode.Original, "你好");
        Assert.Equal("你好", line.Translation);
        Assert.True(line.TranslationBlurred);
    }

    [Fact]
    public void Blur_style_reveals_when_revealed()
    {
        var line = PresentBlur(SubtitleDisplayMode.Original, "你好", revealed: true);
        Assert.Equal("你好", line.Translation);
        Assert.False(line.TranslationBlurred);
    }

    [Fact]
    public void Blur_style_hides_untranslated_line()
    {
        var line = PresentBlur(SubtitleDisplayMode.Original, null);
        Assert.Null(line.Translation);
        Assert.Null(line.StatusText);
    }

    [Fact]
    public void Blur_style_shows_status_when_revealed_untranslated()
    {
        Assert.Equal("未翻译", PresentBlur(SubtitleDisplayMode.Original, null, revealed: true).StatusText);
        Assert.Equal("翻译中…", PresentBlur(SubtitleDisplayMode.Original, null, revealed: true, isTranslating: true).StatusText);
    }

    [Fact]
    public void Bilingual_is_never_blurred()
    {
        var line = PresentBlur(SubtitleDisplayMode.Bilingual, "你好");
        Assert.Equal("你好", line.Translation);
        Assert.False(line.TranslationBlurred);
    }
}
