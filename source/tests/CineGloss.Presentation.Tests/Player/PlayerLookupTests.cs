using CineGloss.Core.Lexicon;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Player.Lookup;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Player;

public sealed class PlayerLookupTests
{
    private static readonly SubtitleLine Line0 = Present(0, "She looked up the word");
    private static readonly SubtitleLine Line1 = Present(1, "The throne");
    private static readonly SubtitleLine Line2 = Present(2, "a well-known man");
    private static readonly SubtitleLine Line3 = Present(3, "Winterfell is cold");
    private static readonly SubtitleLine Line4 = Present(4, "The throne and frequency and valve and tune and transmitter");

    private static SubtitleLine Present(int index, string text) =>
        SubtitleLinePresenter.Present(new Cue(index, TimeSpan.FromSeconds(index * 2), TimeSpan.FromSeconds(index * 2 + 1), text, null),
            SubtitleDisplayMode.Original, null, false);

    private static (PlayerLookup Lookup, FakePlaybackEngine Engine, MemorySettings Settings, ManualTimerFactory Timers)
        Create(ILexicon? lexicon = null, MemorySettings? settings = null)
    {
        var engine = new FakePlaybackEngine();
        settings ??= new MemorySettings();
        var timers = new ManualTimerFactory();
        var lookup = new PlayerLookup(lexicon ?? new StoreLexicon(LexiconFixture.Create()), settings, engine, timers);
        lookup.OnLinesChanged([Line0]);
        lookup.OnPausedChanged(false);
        return (lookup, engine, settings, timers);
    }

    [Fact]
    public void OpenAt_opens_card_immediately_and_pauses()
    {
        var (lookup, engine, _, _) = Create();
        using var _ = lookup;
        Assert.True(lookup.OpenAt(new WordRef(0, 4)));
        Assert.NotNull(lookup.Card);
        Assert.Contains(("SetPaused", true), engine.Calls);
    }

    [Fact]
    public void OpenAt_unresolvable_word_returns_false()
    {
        var (lookup, _, _, _) = Create();
        using var _ = lookup;
        Assert.False(lookup.OpenAt(new WordRef(0, 99)));
        Assert.Null(lookup.Card);
    }

    [Fact]
    public void IsCardFor_matches_opened_word()
    {
        var (lookup, _, _, _) = Create();
        using var _ = lookup;
        Assert.True(lookup.OpenAt(new WordRef(0, 1)));
        Assert.True(lookup.IsCardFor(new WordRef(0, 1)));
        Assert.False(lookup.IsCardFor(new WordRef(0, 4)));
        lookup.CloseCard();
        Assert.False(lookup.IsCardFor(new WordRef(0, 1)));
    }

    [Fact]
    public void Opens_after_100ms()
    {
        var (lookup, _, _, timers) = Create();
        using var _ = lookup;
        lookup.PointerAt(new WordRef(0, 1));
        timers.Advance(TimeSpan.FromMilliseconds(99));
        Assert.Null(lookup.Card);
        timers.Advance(TimeSpan.FromMilliseconds(1));
        Assert.NotNull(lookup.Card);
        Assert.Equal("look", lookup.Card.Headword);
        Assert.Equal(new WordSpan(0, 1, 1), lookup.Card.Span);
    }

    [Fact]
    public void Switches_immediately_while_card_open()
    {
        var (lookup, _, _, timers) = Create();
        using var _ = lookup;
        lookup.PointerAt(new WordRef(0, 1));
        timers.Advance(TimeSpan.FromMilliseconds(100));
        Assert.Equal("look", lookup.Card?.Headword);

        lookup.PointerAt(new WordRef(0, 4));
        Assert.Equal("word", lookup.Card?.Headword);
    }

    [Fact]
    public void Hovered_span_updates_before_card_opens()
    {
        var (lookup, _, _, _) = Create();
        using var _ = lookup;
        lookup.PointerAt(new WordRef(0, 1));
        Assert.Equal(new WordSpan(0, 1, 1), lookup.HoveredSpan);
        Assert.Null(lookup.Card);

        lookup.PointerAt(null);
        Assert.Null(lookup.HoveredSpan);
    }

    [Fact]
    public void Gap_closes_after_250ms()
    {
        var (lookup, _, _, timers) = Create();
        using var _ = lookup;
        lookup.PointerAt(new WordRef(0, 1));
        timers.Advance(TimeSpan.FromMilliseconds(200));
        Assert.NotNull(lookup.Card);

        lookup.PointerAt(null);
        timers.Advance(TimeSpan.FromMilliseconds(249));
        Assert.NotNull(lookup.Card);
        timers.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Null(lookup.Card);
    }

    [Fact]
    public void Returning_cancels_close()
    {
        var (lookup, _, _, timers) = Create();
        using var _ = lookup;
        lookup.PointerAt(new WordRef(0, 1));
        timers.Advance(TimeSpan.FromMilliseconds(200));

        lookup.PointerAt(null);
        timers.Advance(TimeSpan.FromMilliseconds(100));
        lookup.PointerAt(new WordRef(0, 1));
        timers.Advance(TimeSpan.FromSeconds(1));
        Assert.NotNull(lookup.Card);
    }

    [Fact]
    public void Pointer_over_card_keeps_open()
    {
        var (lookup, _, _, timers) = Create();
        using var _ = lookup;
        lookup.PointerAt(new WordRef(0, 1));
        timers.Advance(TimeSpan.FromMilliseconds(200));

        lookup.PointerAt(null);
        lookup.PointerOverCard(true);
        timers.Advance(TimeSpan.FromSeconds(1));
        Assert.NotNull(lookup.Card);

        lookup.PointerOverCard(false);
        timers.Advance(TimeSpan.FromMilliseconds(250));
        Assert.Null(lookup.Card);
    }

    [Fact]
    public void Moving_to_other_word_replaces_card()
    {
        var (lookup, _, _, timers) = Create();
        using var _ = lookup;
        lookup.PointerAt(new WordRef(0, 1));
        timers.Advance(TimeSpan.FromMilliseconds(200));
        Assert.Equal("look", lookup.Card?.Headword);

        lookup.PointerAt(new WordRef(0, 4));
        timers.Advance(TimeSpan.FromMilliseconds(200));
        Assert.Equal("word", lookup.Card?.Headword);
    }

    [Fact]
    public void Compound_parts_do_not_restart()
    {
        var (lookup, _, _, timers) = Create();
        using var _ = lookup;
        lookup.OnLinesChanged([Line2]);

        lookup.PointerAt(new WordRef(2, 1));
        timers.Advance(TimeSpan.FromMilliseconds(150));
        lookup.PointerAt(new WordRef(2, 2));
        timers.Advance(TimeSpan.FromMilliseconds(50));
        Assert.NotNull(lookup.Card);
        Assert.Equal(new WordSpan(2, 1, 2), lookup.Card.Span);
    }

    [Fact]
    public void Auto_pause_and_resume()
    {
        var (lookup, engine, _, timers) = Create();
        using var _ = lookup;
        lookup.PointerAt(new WordRef(0, 1));
        timers.Advance(TimeSpan.FromMilliseconds(200));
        Assert.True(lookup.IsPausedByLookup);
        Assert.Equal(("SetPaused", true), engine.Calls[^1]);

        lookup.CloseCard();
        Assert.False(lookup.IsPausedByLookup);
        Assert.Equal(("SetPaused", false), engine.Calls[^1]);
    }

    [Fact]
    public void Already_paused_stays_paused()
    {
        var (lookup, engine, _, timers) = Create();
        using var _ = lookup;
        lookup.OnPausedChanged(true);

        lookup.PointerAt(new WordRef(0, 1));
        timers.Advance(TimeSpan.FromMilliseconds(200));
        lookup.CloseCard();
        Assert.DoesNotContain(engine.Calls, static c => c.Method == "SetPaused");
    }

    [Fact]
    public void Manual_toggle_cancels_resume()
    {
        var (lookup, engine, _, timers) = Create();
        using var _ = lookup;
        lookup.PointerAt(new WordRef(0, 1));
        timers.Advance(TimeSpan.FromMilliseconds(200));
        lookup.NotifyManualPlayToggle();
        lookup.CloseCard();

        Assert.DoesNotContain(engine.Calls, static c => c.Method == "SetPaused" && c.Value is false);
    }

    [Fact]
    public void Close_resumes_only_after_lookup_pause()
    {
        var (lookup, engine, _, timers) = Create();
        using var _ = lookup;
        lookup.PointerAt(new WordRef(0, 1));
        timers.Advance(TimeSpan.FromMilliseconds(200));

        lookup.PointerAt(new WordRef(0, 4));
        timers.Advance(TimeSpan.FromMilliseconds(200));
        Assert.Equal("word", lookup.Card?.Headword);

        lookup.CloseCard();
        Assert.Single(engine.Calls, static c => c.Method == "SetPaused" && c.Value is false);
    }

    [Fact]
    public void Auto_pause_setting_off()
    {
        var settings = new MemorySettings();
        settings.Update(s => s with { Lookup = s.Lookup with { AutoPause = false } });
        var (lookup, engine, _, timers) = Create(settings: settings);
        using var _ = lookup;

        lookup.PointerAt(new WordRef(0, 1));
        timers.Advance(TimeSpan.FromMilliseconds(200));
        lookup.CloseCard();
        Assert.DoesNotContain(engine.Calls, static c => c.Method == "SetPaused");
    }

    [Fact]
    public void Unrecorded_card_does_not_pause()
    {
        var (lookup, engine, _, timers) = Create();
        using var _ = lookup;
        lookup.OnLinesChanged([Line3]);

        lookup.PointerAt(new WordRef(3, 0));
        timers.Advance(TimeSpan.FromMilliseconds(200));
        Assert.NotNull(lookup.Card);
        Assert.Equal("Winterfell", lookup.Card.Headword);
        Assert.DoesNotContain(engine.Calls, static c => c.Method == "SetPaused");
    }

    [Fact]
    public void Line_change_closes_and_resumes()
    {
        var (lookup, engine, _, timers) = Create();
        using var _ = lookup;
        lookup.PointerAt(new WordRef(0, 1));
        timers.Advance(TimeSpan.FromMilliseconds(200));

        lookup.OnLinesChanged([Line1]);
        Assert.Null(lookup.Card);
        Assert.Equal(("SetPaused", false), engine.Calls[^1]);
    }

    [Fact]
    public void Lines_without_words_close()
    {
        var (lookup, _, _, timers) = Create();
        using var _ = lookup;
        lookup.PointerAt(new WordRef(0, 1));
        timers.Advance(TimeSpan.FromMilliseconds(200));

        lookup.OnLinesChanged([new SubtitleLine(0, null, "译文", true, null, false)]);
        Assert.Null(lookup.Card);
    }

    [Fact]
    public void Close_card_reports_result()
    {
        var (lookup, _, _, timers) = Create();
        using var _ = lookup;
        lookup.PointerAt(new WordRef(0, 1));
        timers.Advance(TimeSpan.FromMilliseconds(200));

        Assert.True(lookup.CloseCard());
        Assert.Null(lookup.Card);
        Assert.False(lookup.CloseCard());
    }

    [Fact]
    public void Unavailable_lexicon_ignores_pointer()
    {
        var engine = new FakePlaybackEngine();
        var timers = new ManualTimerFactory();
        using var lookup = new PlayerLookup(null, new MemorySettings(), engine, timers);
        lookup.OnLinesChanged([Line0]);

        Assert.False(lookup.IsAvailable);
        Assert.Null(lookup.ForLine(Line0));
        lookup.PointerAt(new WordRef(0, 1));
        timers.Advance(TimeSpan.FromSeconds(1));
        Assert.Null(lookup.Card);
    }

    [Fact]
    public void Analysis_is_cached_per_cue()
    {
        var inner = new StoreLexicon(LexiconFixture.Create());
        var counting = new CountingLexicon(inner);
        var (lookup, _, _, _) = Create(lexicon: counting);
        using var disposable = lookup;

        _ = lookup.ForLine(Line0);
        _ = lookup.ForLine(Line0);
        Assert.Equal(1, counting.AnalyzeCalls);

        for (var i = 1; i <= 17; i++)
            _ = lookup.ForLine(Present(i, "The throne"));

        var before = counting.AnalyzeCalls;
        _ = lookup.ForLine(Line0);
        Assert.Equal(before + 1, counting.AnalyzeCalls);
    }

    [Fact]
    public void Marks_follow_rules()
    {
        var (lookup, _, _, _) = Create();
        using var _ = lookup;

        var result = lookup.ForLine(Line4);
        Assert.NotNull(result);
        Assert.Equal(
            [
                ExamMark.None, ExamMark.Kaoyan, ExamMark.None, ExamMark.Kaoyan, ExamMark.None,
                ExamMark.Cet6, ExamMark.None, ExamMark.None, ExamMark.None, ExamMark.None
            ],
            result.Marks);
    }

    [Fact]
    public void Kaoyan_off_falls_back_to_cet6()
    {
        var settings = new MemorySettings();
        settings.Update(s => s with { Lookup = s.Lookup with { MarkKaoyan = false } });
        var (lookup, _, _, _) = Create(settings: settings);
        using var _ = lookup;

        var result = lookup.ForLine(Line4);
        Assert.NotNull(result);
        Assert.Equal(ExamMark.Cet6, result.Marks[1]);
        Assert.Equal(ExamMark.Cet6, result.Marks[3]);
        Assert.Equal(ExamMark.Cet6, result.Marks[5]);
    }

    [Fact]
    public void Settings_change_raises_marks_changed()
    {
        var (lookup, _, settings, _) = Create();
        using var _ = lookup;

        var raised = 0;
        lookup.MarksChanged += (_, _) => raised++;

        Assert.Equal(ExamMark.Cet6, lookup.ForLine(Line4)!.Marks[5]);

        settings.Update(s => s with { Lookup = s.Lookup with { MarkCet6 = false } });
        Assert.Equal(1, raised);
        Assert.Equal(ExamMark.None, lookup.ForLine(Line4)!.Marks[5]);

        settings.Update(s => s with { Lookup = s.Lookup with { AutoPause = false } });
        Assert.Equal(1, raised);
    }

    [Fact]
    public void Compound_parts_share_mark()
    {
        var (lookup, _, _, _) = Create();
        using var _ = lookup;

        var result = lookup.ForLine(Line2);
        Assert.NotNull(result);
        Assert.Equal([ExamMark.None, ExamMark.Cet6, ExamMark.Cet6, ExamMark.None], result.Marks);
    }

    [Fact]
    public void Reference_line_answers_between_cues()
    {
        var (lookup, _, _, _) = Create();
        using var _ = lookup;

        lookup.OnReferenceLineChanged(Line0);
        lookup.OnLinesChanged([]);
        Assert.True(lookup.OpenAt(new WordRef(0, 1)));
        Assert.NotNull(lookup.Card);

        lookup.OnLinesChanged([]);
        Assert.NotNull(lookup.Card);

        lookup.OnReferenceLineChanged(Line1);
        Assert.Null(lookup.Card);
    }

    [Fact]
    public void Reference_line_change_keeps_card_of_visible_cue()
    {
        var (lookup, _, _, _) = Create();
        using var _ = lookup;

        Assert.True(lookup.OpenAt(new WordRef(0, 1)));
        lookup.OnReferenceLineChanged(Line1);
        Assert.NotNull(lookup.Card);
    }

    [Fact]
    public void Reference_line_on_new_track_drops_cached_analysis()
    {
        var (lookup, _, _, _) = Create();
        using var _ = lookup;

        lookup.OnReferenceLineChanged(Line0, "a");
        Assert.True(lookup.OpenAt(new WordRef(0, 1)));
        Assert.Equal("look", lookup.Card?.Headword);

        lookup.OnReferenceLineChanged(Present(0, "The throne"), "b");
        Assert.True(lookup.OpenAt(new WordRef(0, 1)));
        Assert.Equal("throne", lookup.Card?.Headword);
    }

    [Fact]
    public void Lexicon_arriving_later_enables_lookup()
    {
        var engine = new FakePlaybackEngine();
        var timers = new ManualTimerFactory();
        using var lookup = new PlayerLookup(null, new MemorySettings(), engine, timers, lexiconPending: true);
        lookup.OnLinesChanged([Line0]);

        Assert.Equal(LexiconAvailability.Preparing, lookup.Availability);
        Assert.False(lookup.OpenAt(new WordRef(0, 1)));

        var marksChanged = 0;
        lookup.MarksChanged += (_, _) => marksChanged++;
        lookup.SetLexicon(new StoreLexicon(LexiconFixture.Create()));

        Assert.Equal(LexiconAvailability.Ready, lookup.Availability);
        Assert.Equal(1, marksChanged);
        Assert.True(lookup.OpenAt(new WordRef(0, 1)));
        Assert.NotNull(lookup.Card);
    }

    private sealed class CountingLexicon(ILexicon inner) : ILexicon
    {
        public int AnalyzeCalls { get; private set; }
        public LookupResult? Lookup(string surfaceWord) => inner.Lookup(surfaceWord);
        public bool IsBasicWord(string lemma) => inner.IsBasicWord(lemma);
        public SentenceAnalysis Analyze(IReadOnlyList<TextSegment> segments)
        {
            AnalyzeCalls++;
            return inner.Analyze(segments);
        }
    }
}
