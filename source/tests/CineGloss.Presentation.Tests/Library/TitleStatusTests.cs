using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Library;

namespace CineGloss.Presentation.Tests.Library;

public sealed class TitleStatusTests
{
    [Fact]
    public void Movie_prefers_active_then_translated_then_partial()
    {
        var untranslated = new VideoTranslationStatus(VideoTranslationState.NotTranslated, 0, 100, false);
        var partial = new VideoTranslationStatus(VideoTranslationState.Partial, 30, 100, false);
        var translated = new VideoTranslationStatus(VideoTranslationState.Translated, 100, 100, false);
        var active = new VideoTranslationStatus(VideoTranslationState.Partial, 40, 100, true);

        Assert.Equal(new StatusTag("翻译中 40%", StatusTone.Accent), TitleStatus.ForMovie([untranslated, partial, translated, active]));
        Assert.Equal(new StatusTag("已翻译", StatusTone.Success), TitleStatus.ForMovie([untranslated, partial, translated]));
        Assert.Equal(new StatusTag("部分翻译", StatusTone.Warning), TitleStatus.ForMovie([untranslated, partial]));
        Assert.Null(TitleStatus.ForMovie([untranslated]));
    }

    [Fact]
    public void Show_tag_only_while_an_episode_translates()
    {
        var translated = new VideoTranslationStatus(VideoTranslationState.Translated, 100, 100, false);
        var partial = new VideoTranslationStatus(VideoTranslationState.Partial, 30, 100, false);
        var active = new VideoTranslationStatus(VideoTranslationState.Partial, 40, 100, true);

        Assert.Null(TitleStatus.ForShow([translated, partial]));
        Assert.Equal(new StatusTag("翻译中 40%", StatusTone.Accent), TitleStatus.ForShow([translated, active]));
    }

    [Fact]
    public void Untranslated_file_has_no_tag()
    {
        var untranslated = new VideoTranslationStatus(VideoTranslationState.NotTranslated, 0, 100, false);
        Assert.Null(TitleStatus.ForFile(untranslated));
    }
}
