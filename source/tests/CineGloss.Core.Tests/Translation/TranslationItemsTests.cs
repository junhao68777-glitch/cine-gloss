using CineGloss.Core.Lexicon;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Requests;
using Xunit;

namespace CineGloss.Core.Tests.Translation;

public sealed class TranslationItemsTests
{
    private readonly StoreLexicon lexicon = new(LexiconFixture.Create());

    [Theory]
    [InlineData("♪ ♪")]
    [InlineData("  ")]
    [InlineData("<i>...</i>")]
    [InlineData("1984")]
    public void No_letters_is_passthrough(string text) =>
        Assert.True(TranslationItems.IsPassthrough(text));

    [Fact]
    public void Letters_are_not_passthrough() =>
        Assert.False(TranslationItems.IsPassthrough("<i>Hi</i>"));

    [Fact]
    public void Unlisted_words_are_units_without_entries()
    {
        var cue = new Cue(3, default, default, "The dragon went to Winterfell, winterfell!", null);
        // "to" is also not in LexiconFixture, so use only words present in LexiconFixture plus Winterfell.
        var cue2 = new Cue(3, default, default, "The dragon went in Winterfell, winterfell!", null);
        Assert.Equal(["Winterfell"], TranslationItems.Create(cue2, lexicon).Unlisted);
        Assert.Contains("Winterfell", TranslationItems.Create(cue, lexicon).Unlisted);
    }

    [Fact]
    public void No_lexicon_has_no_unlisted()
    {
        var cue = new Cue(3, default, default, "Winterfell is cold.", null);
        Assert.Empty(TranslationItems.Create(cue, null).Unlisted);
    }
}
