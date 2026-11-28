using CineGloss.Core.Lexicon;
using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Tests.Lexicon;

public sealed class SentenceAnalysisTests
{
    private readonly StoreLexicon _lexicon = new(LexiconFixture.Create());

    [Fact]
    public void Units_follow_word_order()
    {
        var analysis = _lexicon.Analyze(CueText.Segment("Look up, he said."));
        Assert.Equal(4, analysis.Units.Count);
        Assert.Equal("look", analysis.Units[0].Key);
        Assert.Equal("up", analysis.Units[1].Key);
        Assert.Equal("he", analysis.Units[2].Key);
        Assert.Null(analysis.Units[3].Lookup);
        Assert.Equal("said", analysis.Units[3].Key);
    }

    [Fact]
    public void Inflected_phrase_matches()
    {
        var analysis = _lexicon.Analyze(CueText.Segment("She looked up the word"));
        var match = Assert.Single(analysis.Phrases);
        Assert.Equal(1, match.FirstUnit);
        Assert.Equal(2, match.LastUnit);
        Assert.Equal("look up", match.Phrase.Phrase);
    }

    [Fact]
    public void Longest_phrase_wins()
    {
        var analysis = _lexicon.Analyze(CueText.Segment("come up with it"));
        var match = Assert.Single(analysis.Phrases);
        Assert.Equal(0, match.FirstUnit);
        Assert.Equal(2, match.LastUnit);
        Assert.Equal("come up with", match.Phrase.Phrase);
    }

    [Fact]
    public void Punctuation_breaks_phrase()
    {
        var analysis = _lexicon.Analyze(CueText.Segment("Look. Up there"));
        Assert.Empty(analysis.Phrases);
    }

    [Fact]
    public void Line_break_keeps_phrase()
    {
        var analysis = _lexicon.Analyze(CueText.Segment("look\nup"));
        var match = Assert.Single(analysis.Phrases);
        Assert.Equal("look up", match.Phrase.Phrase);
    }

    [Fact]
    public void Exact_text_preferred_for_shared_key()
    {
        var left = _lexicon.Analyze(CueText.Segment("left behind"));
        Assert.Equal("left behind", Assert.Single(left.Phrases).Phrase.Phrase);

        var leave = _lexicon.Analyze(CueText.Segment("leave behind"));
        Assert.Equal("leave behind", Assert.Single(leave.Phrases).Phrase.Phrase);
    }

    [Fact]
    public void Dictionary_compound_is_one_unit()
    {
        var analysis = _lexicon.Analyze(CueText.Segment("a well-known man"));
        Assert.Equal(3, analysis.Units.Count);
        Assert.Equal(1, analysis.Units[1].FirstWord);
        Assert.Equal(2, analysis.Units[1].LastWord);
        Assert.Equal("well-known", analysis.Units[1].Text);
        Assert.Equal(1, analysis.UnitIndexOfWord(1));
        Assert.Equal(analysis.UnitIndexOfWord(1), analysis.UnitIndexOfWord(2));
    }

    [Fact]
    public void Unknown_compound_splits()
    {
        var analysis = _lexicon.Analyze(CueText.Segment("run-tune"));
        Assert.Equal(2, analysis.Units.Count);
        Assert.Equal("run", analysis.Units[0].Text);
        Assert.Equal("tune", analysis.Units[1].Text);
    }

    [Fact]
    public void PhraseOf_prefers_longest_then_earliest()
    {
        var analysis = _lexicon.Analyze(CueText.Segment("come up with"));
        var match = analysis.PhraseOf(1);
        Assert.NotNull(match);
        Assert.Equal("come up with", match.Phrase.Phrase);
    }

    [Fact]
    public void PhraseKeyOf_uses_runtime_rules()
    {
        Assert.Equal("look up", _lexicon.PhraseKeyOf("looked up"));
        Assert.Equal("leave behind", _lexicon.PhraseKeyOf("left behind"));
        Assert.Null(_lexicon.PhraseKeyOf("look"));
        Assert.Null(_lexicon.PhraseKeyOf("a b c d e f"));
        Assert.Null(_lexicon.PhraseKeyOf("x 2 y"));
        Assert.Null(_lexicon.PhraseKeyOf("A.D. 2000"));
    }
}
