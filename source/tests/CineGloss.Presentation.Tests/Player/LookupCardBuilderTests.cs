using CineGloss.Core.Lexicon;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Presentation.Player.Lookup;

namespace CineGloss.Presentation.Tests.Player;

public sealed class LookupCardBuilderTests
{
    private readonly StoreLexicon _lexicon = new(LexiconFixture.Create());

    private LookupCard BuildFor(string sentence, int unitIndex, int cueIndex = 0)
    {
        var analysis = _lexicon.Analyze(CueText.Segment(sentence));
        return LookupCardBuilder.Build(cueIndex, analysis, unitIndex);
    }

    [Fact]
    public void Inflected_basic_word()
    {
        var card = BuildFor("She is running", 2);
        Assert.Equal("run", card.Headword);
        Assert.Equal("英 /rʌn/  美 /rʌn/", card.Phonetics);
        Assert.Equal("running → run（词形还原）", card.InflectionHint);
        Assert.Empty(card.Tags);
        Assert.Null(card.Context);
        Assert.Equal("基础词：不生成本句释义", card.Note);
        Assert.NotNull(card.Own);
        Assert.Equal("running", card.Own.Word);
        Assert.Equal(["n. 赛跑, 流出, 运转", "a. 流动的, 跑着的"], card.Own.Senses);
        Assert.True(card.PausesPlayback);
    }

    [Fact]
    public void Exam_word()
    {
        var card = BuildFor("The throne", 1);
        Assert.Equal([ExamLabel.Kaoyan, ExamLabel.Cet6], card.Tags);
        Assert.Equal(new ContextBox("翻译这一句后生成", true), card.Context);
        Assert.Null(card.Note);
        Assert.Equal("英 /θrəʊn/  美 /θroʊn/", card.Phonetics);
    }

    [Fact]
    public void Beyond_word_with_us_only()
    {
        var card = BuildFor("A transmitter", 1);
        Assert.Equal([ExamLabel.Beyond], card.Tags);
        Assert.Equal("美 /trænzˈmɪtər/", card.Phonetics);
    }

    [Fact]
    public void Two_uk_readings()
    {
        var card = BuildFor("Read it", 0);
        Assert.Equal("英 /riːd/、/red/", card.Phonetics);
    }

    [Fact]
    public void No_phonetics()
    {
        var card = BuildFor("A valve", 1);
        Assert.Null(card.Phonetics);
    }

    [Fact]
    public void Phrase_member()
    {
        var card = BuildFor("She looked up the word", 1);
        Assert.Equal(new PhraseBox("look up", "查阅, 查找", "翻译这一句后生成"), card.Phrase);
        Assert.Equal("look", card.Headword);
        Assert.Equal("基础词：不生成本句释义", card.Note);
    }

    [Fact]
    public void Unrecorded_word()
    {
        var card = BuildFor("Winterfell is cold", 0);
        Assert.Equal("Winterfell", card.Headword);
        Assert.Equal("词典未收录", card.Note);
        Assert.Equal(new ContextBox("翻译这一句后生成", true), card.Context);
        Assert.Empty(card.Senses);
        Assert.Empty(card.Tags);
        Assert.Null(card.Phonetics);
        Assert.Null(card.InflectionHint);
        Assert.Null(card.Own);
        Assert.False(card.PausesPlayback);
    }

    [Fact]
    public void Compound_card()
    {
        var card = BuildFor("a well-known man", 1, cueIndex: 7);
        Assert.Equal("well-known", card.Headword);
        Assert.Equal(new WordSpan(7, 1, 2), card.Span);
        Assert.Equal([ExamLabel.Cet6], card.Tags);
    }

    [Fact]
    public void Translated_with_gloss_shows_context()
    {
        var segments = CueText.Segment("The throne");
        var analysis = _lexicon.Analyze(segments);
        var ctx = new CueGlossContext([new Gloss("throne", "铁王座")], segments, _lexicon);

        var card = LookupCardBuilder.Build(0, analysis, 1, ctx);
        Assert.Equal(new ContextBox("铁王座", IsPending: false), card.Context);
    }

    [Fact]
    public void Glossary_fallback_for_unlisted()
    {
        var segments = CueText.Segment("Winterfell is cold");
        var analysis = _lexicon.Analyze(segments);
        var context = new CueGlossContext([], segments, _lexicon)
        {
            Glossary = [new("winterfell", "临冬城", "地名")]
        };

        var card = LookupCardBuilder.Build(0, analysis, 0, context);
        Assert.Equal(new ContextBox("临冬城（对照表）", IsPending: false), card.Context);
    }

    [Fact]
    public void Translated_unlisted_without_gloss_shows_missing_note()
    {
        var segments = CueText.Segment("Winterfell is cold");
        var analysis = _lexicon.Analyze(segments);
        var ctx = new CueGlossContext([], segments, _lexicon);

        var card = LookupCardBuilder.Build(0, analysis, 0, ctx);
        Assert.Equal(new ContextBox("没有生成这个词的本句释义", IsPending: true), card.Context);
        Assert.False(card.PausesPlayback);
    }

    [Fact]
    public void Translated_listed_without_gloss_hides_context()
    {
        var segments = CueText.Segment("The throne");
        var analysis = _lexicon.Analyze(segments);
        var ctx = new CueGlossContext([], segments, _lexicon);

        var card = LookupCardBuilder.Build(0, analysis, 1, ctx);
        Assert.Null(card.Context);
    }

    [Fact]
    public void Phrase_context_line_from_gloss_or_removed()
    {
        var segments = CueText.Segment("She looked up the word");
        var analysis = _lexicon.Analyze(segments);

        var withGloss = LookupCardBuilder.Build(0, analysis, 1, new CueGlossContext([new Gloss("look up", "查阅")], segments, _lexicon));
        Assert.Equal("查阅", withGloss.Phrase?.ContextText);

        var withoutGloss = LookupCardBuilder.Build(0, analysis, 1, new CueGlossContext([], segments, _lexicon));
        Assert.Null(withoutGloss.Phrase?.ContextText);
    }

    [Fact]
    public void Card_with_gloss_pauses()
    {
        var segments = CueText.Segment("Winterfell is cold");
        var analysis = _lexicon.Analyze(segments);
        var ctx = new CueGlossContext([new Gloss("Winterfell", "临冬城")], segments, _lexicon);

        var card = LookupCardBuilder.Build(0, analysis, 0, ctx);
        Assert.Equal(new ContextBox("临冬城", IsPending: false), card.Context);
        Assert.True(card.PausesPlayback);
    }
}
