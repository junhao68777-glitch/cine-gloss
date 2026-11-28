using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Player.Translation;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Player;

public sealed class LineTranslationRevealTests
{
    [Fact]
    public void Toggle_shows_then_hides()
    {
        var reveal = new LineTranslationReveal(new MemorySettings());
        Assert.Null(reveal.Toggle(SubtitleDisplayMode.Original, 3));
        Assert.Equal(3, reveal.RevealedCue);

        Assert.Null(reveal.Toggle(SubtitleDisplayMode.Original, 3));
        Assert.Null(reveal.RevealedCue);
    }

    [Fact]
    public void Cue_change_hides_unless_paused()
    {
        var reveal = new LineTranslationReveal(new MemorySettings());
        reveal.Toggle(SubtitleDisplayMode.Original, 3);

        reveal.OnCurrentCueChanged(4, isPaused: true);
        Assert.Equal(3, reveal.RevealedCue);

        reveal.OnCurrentCueChanged(4, isPaused: false);
        Assert.Null(reveal.RevealedCue);
    }

    [Fact]
    public void Other_modes_return_hint()
    {
        var reveal = new LineTranslationReveal(new MemorySettings());
        Assert.Equal("当前模式已显示译文", reveal.Toggle(SubtitleDisplayMode.Bilingual, 1));
        Assert.Equal("当前模式已显示译文", reveal.Toggle(SubtitleDisplayMode.Translation, 1));
        Assert.Null(reveal.RevealedCue);
    }

    [Fact]
    public void Manual_pause_reveals_when_enabled()
    {
        var settings = new MemorySettings();
        settings.Update(s => s with { Subtitle = s.Subtitle with { ShowTranslationOnManualPause = true } });
        var reveal = new LineTranslationReveal(settings);

        reveal.OnManualPause(SubtitleDisplayMode.Original, 5);
        Assert.Equal(5, reveal.RevealedCue);
    }

    [Fact]
    public void Manual_pause_does_nothing_when_disabled()
    {
        var reveal = new LineTranslationReveal(new MemorySettings());
        reveal.OnManualPause(SubtitleDisplayMode.Original, 5);
        Assert.Null(reveal.RevealedCue);
    }

    [Fact]
    public void Reveal_from_pause_lasts_until_cue_ends()
    {
        var settings = new MemorySettings();
        settings.Update(s => s with { Subtitle = s.Subtitle with { ShowTranslationOnManualPause = true } });
        var reveal = new LineTranslationReveal(settings);

        reveal.OnManualPause(SubtitleDisplayMode.Original, 5);
        Assert.Equal(5, reveal.RevealedCue);

        // Resumed on same cue: stays revealed
        reveal.OnCurrentCueChanged(5, isPaused: false);
        Assert.Equal(5, reveal.RevealedCue);

        // Moves to next cue (or gap): clears
        reveal.OnCurrentCueChanged(6, isPaused: false);
        Assert.Null(reveal.RevealedCue);
    }
}
