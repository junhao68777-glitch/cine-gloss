using CineGloss.DictBuilder.Phonetics;

namespace CineGloss.DictBuilder.Tests.Phonetics;

public sealed class ArpabetToIpaTests
{
    [Theory]
    [InlineData("W AO1 T ER0", "ˈwɔːtər")]
    [InlineData("G ER0 AA1 ZH", "ɡəˈrɑːʒ")]
    [InlineData("T AH0 M EY1 T OW2", "təˈmeɪtoʊ")]
    [InlineData("V AY1 T AH0 M AH0 N", "ˈvaɪtəmən")]
    [InlineData("R UW1 T", "ruːt")]
    [InlineData("IY1 DH ER0", "ˈiːðər")]
    [InlineData("P R AY1 V AH0 S IY0", "ˈpraɪvəsi")]
    [InlineData("D EY1 T AH0", "ˈdeɪtə")]
    [InlineData("AE0 D V ER1 T AH0 Z M AH0 N T", "ædˈvɜːrtəzmənt")]
    [InlineData("S K EH1 JH UW0 L", "ˈskedʒul")]
    [InlineData("K AH0 M P Y UW1 T ER0", "kəmˈpjuːtər")]
    [InlineData("IH2 N T EH1 N D", "ɪnˈtend")]
    [InlineData("IH2 L EH2 K T R AA1 N IH0 K S", "ɪˌlekˈtrɑːnɪks")]
    public void Converts_check_words(string arpabet, string expected)
    {
        Assert.Equal(expected, ArpabetToIpa.Convert(arpabet));
    }
}
