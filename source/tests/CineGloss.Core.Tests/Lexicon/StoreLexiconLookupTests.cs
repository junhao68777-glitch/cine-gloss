using CineGloss.Core.Lexicon;

namespace CineGloss.Core.Tests.Lexicon;

public sealed class StoreLexiconLookupTests
{
    private readonly StoreLexicon _lexicon = new(LexiconFixture.Create());

    [Fact]
    public void Running_shows_run_with_own_senses()
    {
        var result = _lexicon.Lookup("running");
        Assert.NotNull(result);
        Assert.Equal("run", result.Entry.Word);
        Assert.Equal("running", result.InflectedFrom);
        Assert.Equal(["n. 赛跑, 流出, 运转", "a. 流动的, 跑着的"], result.OwnSenses);
    }

    [Fact]
    public void Went_and_cities_have_no_own_senses()
    {
        var went = _lexicon.Lookup("went");
        Assert.NotNull(went);
        Assert.Equal("go", went.Entry.Word);
        Assert.Equal("went", went.InflectedFrom);
        Assert.Empty(went.OwnSenses);

        var cities = _lexicon.Lookup("cities");
        Assert.NotNull(cities);
        Assert.Equal("city", cities.Entry.Word);
        Assert.Equal("cities", cities.InflectedFrom);
        Assert.Empty(cities.OwnSenses);
    }

    [Fact]
    public void Left_keeps_only_independent_sense()
    {
        var left = _lexicon.Lookup("left");
        Assert.NotNull(left);
        Assert.Equal("leave", left.Entry.Word);
        Assert.Equal("left", left.InflectedFrom);
        Assert.Equal(["a. 左边的"], left.OwnSenses);
    }

    [Fact]
    public void Domain_only_senses_are_not_own()
    {
        var tuned = _lexicon.Lookup("tuned");
        Assert.NotNull(tuned);
        Assert.Equal("tune", tuned.Entry.Word);
        Assert.Empty(tuned.OwnSenses);

        var isResult = _lexicon.Lookup("is");
        Assert.NotNull(isResult);
        Assert.Equal("be", isResult.Entry.Word);
        Assert.Empty(isResult.OwnSenses);
    }

    [Fact]
    public void Looked_sense_mentioning_lemma_is_dropped()
    {
        var looked = _lexicon.Lookup("looked");
        Assert.NotNull(looked);
        Assert.Equal("look", looked.Entry.Word);
        Assert.Empty(looked.OwnSenses);
    }

    [Fact]
    public void Reverse_table_resolves_ran()
    {
        var ran = _lexicon.Lookup("ran");
        Assert.NotNull(ran);
        Assert.Equal("run", ran.Entry.Word);
        Assert.Equal("ran", ran.InflectedFrom);
        Assert.Empty(ran.OwnSenses);
    }

    [Theory]
    [InlineData("dragons", "dragon")]
    [InlineData("carried", "carry")]
    [InlineData("stopping", "stop")]
    [InlineData("hoped", "hope")]
    [InlineData("boxes", "box")]
    [InlineData("babies", "baby")]
    public void Rules_restore_regular_forms(string surface, string expectedLemma)
    {
        var result = _lexicon.Lookup(surface);
        Assert.NotNull(result);
        Assert.Equal(expectedLemma, result.Entry.Word);
        Assert.Equal(surface, result.InflectedFrom);
    }

    [Fact]
    public void Rule_result_must_exist()
    {
        Assert.Null(_lexicon.Lookup("xyzzies"));
    }

    [Fact]
    public void Contractions_are_stripped()
    {
        var hell = _lexicon.Lookup("he'll");
        Assert.NotNull(hell);
        Assert.Equal("he", hell.Entry.Word);
        Assert.Equal("he'll", hell.InflectedFrom);

        Assert.Null(_lexicon.Lookup("Jon's"));
    }

    [Fact]
    public void Case_and_curly_apostrophe_are_normalized()
    {
        var result = _lexicon.Lookup("He’ll");
        Assert.NotNull(result);
        Assert.Equal("he", result.Entry.Word);
        Assert.Equal("he'll", result.Surface);
        Assert.Equal("he'll", result.InflectedFrom);
    }

    [Fact]
    public void Missing_lemma_entry_keeps_word()
    {
        var result = _lexicon.Lookup("foo");
        Assert.NotNull(result);
        Assert.Equal("foo", result.Entry.Word);
        Assert.Null(result.InflectedFrom);
    }

    [Fact]
    public void Basic_word_check_uses_tags()
    {
        Assert.True(_lexicon.IsBasicWord("tune"));
        Assert.False(_lexicon.IsBasicWord("throne"));
        Assert.False(_lexicon.IsBasicWord("nope"));
    }
}
