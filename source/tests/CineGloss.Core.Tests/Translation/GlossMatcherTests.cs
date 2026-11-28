using CineGloss.Core.Lexicon;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;

namespace CineGloss.Core.Tests.Translation;

public sealed class GlossMatcherTests
{
    private readonly StoreLexicon lexicon = new(LexiconFixture.Create());

    [Fact]
    public void Matches_surface_word()
    {
        var segments = CueText.Segment("The throne is cold");
        var analysis = lexicon.Analyze(segments);
        var result = GlossMatcher.Match(analysis, 1, [new Gloss("throne", "铁王座")], segments, lexicon);
        Assert.Equal("铁王座", result.UnitMeaning);
        Assert.Null(result.PhraseMeaning);
    }

    [Fact]
    public void Matches_by_lemma()
    {
        var segments = CueText.Segment("She went home");
        var analysis = lexicon.Analyze(segments);
        var result = GlossMatcher.Match(analysis, 1, [new Gloss("go", "前往")], segments, lexicon);
        Assert.Equal("前往", result.UnitMeaning);
    }

    [Fact]
    public void Phrase_gloss_goes_to_phrase_box()
    {
        var segments = CueText.Segment("She looked up the word");
        var analysis = lexicon.Analyze(segments);
        Assert.NotNull(analysis.PhraseOf(1));

        // Term uses dictionary form "look up" while sentence has "looked up"
        var result = GlossMatcher.Match(analysis, 1, [new Gloss("look up", "查阅")], segments, lexicon);
        Assert.Equal("查阅", result.PhraseMeaning);
        Assert.Null(result.UnitMeaning);

        // Reverse: sentence has base form "look up" while gloss term has inflected "looked up"
        var baseSegments = CueText.Segment("They look up the word");
        var baseAnalysis = lexicon.Analyze(baseSegments);
        Assert.NotNull(baseAnalysis.PhraseOf(1));
        var reverse = GlossMatcher.Match(baseAnalysis, 1, [new Gloss("looked up", "查阅")], baseSegments, lexicon);
        Assert.Equal("查阅", reverse.PhraseMeaning);
    }

    [Fact]
    public void Multiword_gloss_covering_unit_is_used_when_no_single()
    {
        var segments = CueText.Segment("The iron throne waits");
        var analysis = lexicon.Analyze(segments);
        var result = GlossMatcher.Match(analysis, 2, [new Gloss("iron throne", "铁王座")], segments, lexicon);
        Assert.Equal("iron throne：铁王座", result.UnitMeaning);
    }

    [Fact]
    public void Case_is_ignored()
    {
        var segments = CueText.Segment("Winterfell is cold");
        var analysis = lexicon.Analyze(segments);
        var result = GlossMatcher.Match(analysis, 0, [new Gloss("WINTERFELL", "临冬城")], segments, lexicon);
        Assert.Equal("临冬城", result.UnitMeaning);
    }
}
