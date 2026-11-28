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
}
