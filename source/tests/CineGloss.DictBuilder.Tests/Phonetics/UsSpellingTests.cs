using CineGloss.DictBuilder.Phonetics;

namespace CineGloss.DictBuilder.Tests.Phonetics;

public sealed class UsSpellingTests
{
    [Theory]
    [InlineData("flavour", "flavor")]
    [InlineData("labourer", "laborer")]
    [InlineData("favourable", "favorable")]
    [InlineData("organise", "organize")]
    [InlineData("organisation", "organization")]
    [InlineData("analyse", "analyze")]
    [InlineData("litre", "liter")]
    [InlineData("offence", "offense")]
    [InlineData("catalogue", "catalog")]
    [InlineData("travelled", "traveled")]
    [InlineData("appal", "appall")]
    [InlineData("anaemia", "anemia")]
    [InlineData("foetus", "fetus")]
    [InlineData("programme", "program")]
    [InlineData("mould", "mold")]
    [InlineData("gaol", "jail")]
    [InlineData("grey", "gray")]
    [InlineData("tyre", "tire")]
    public void Candidates_include_us_spelling(string uk, string expectedUs)
    {
        Assert.Contains(expectedUs, UsSpelling.Candidates(uk));
    }

    [Fact]
    public void Plain_word_has_no_candidates()
    {
        Assert.Empty(UsSpelling.Candidates("water"));
    }
}
