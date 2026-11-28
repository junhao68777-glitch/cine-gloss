using CineGloss.DictBuilder.Phonetics;

namespace CineGloss.DictBuilder.Tests.Phonetics;

public sealed class EcdictPhoneticTests
{
    [Theory]
    [InlineData("'vaitәmin", "ˈvaɪtəmɪn")]
    [InlineData("'wɔ:tə", "ˈwɔːtə")]
    [InlineData("hʊd", "hʊd")]
    [InlineData("kəu; kə", "kəʊ")]
    [InlineData(",skrɑ:vən'hɑ:ɡə", "ˌskrɑːvənˈhɑːɡə")]
    [InlineData("'leibə", "ˈleɪbə")]
    public void Converts_old_notation(string phonetic, string expected)
    {
        Assert.Equal(expected, EcdictPhonetic.Convert(phonetic));
    }

    [Fact]
    public void Empty_returns_null()
    {
        Assert.Null(EcdictPhonetic.Convert(""));
        Assert.Null(EcdictPhonetic.Convert("   "));
    }
}
