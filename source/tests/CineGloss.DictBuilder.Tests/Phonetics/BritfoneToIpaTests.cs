using CineGloss.DictBuilder.Phonetics;

namespace CineGloss.DictBuilder.Tests.Phonetics;

public sealed class BritfoneToIpaTests
{
    [Theory]
    [InlineData("w ˈɔː t ə", "ˈwɔːtə")]
    [InlineData("ʃ ˈɛ dʒ uː l", "ˈʃedʒuːl")]
    [InlineData("s k ˈɛ dʒ uː l", "ˈskedʒuːl")]
    [InlineData("t ə m ˈɑː t ˌəʊ", "təˈmɑːtəʊ")]
    [InlineData("g ˈæ ɹ ɑː ʒ", "ˈɡærɑːʒ")]
    [InlineData("ɹ ˈiː d", "riːd")]
    [InlineData("b ˈɐ t ə", "ˈbʌtə")]
    [InlineData("h ˈɛə", "heə")]
    [InlineData("w ˈɔː t ə m ˌɛ l ə n", "ˈwɔːtəˌmelən")]
    public void Converts_britfone(string phonemes, string expected)
    {
        Assert.Equal(expected, BritfoneToIpa.Convert(phonemes));
    }
}
