using CineGloss.Core.Lexicon;
using CineGloss.Core.Subtitles;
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
}
