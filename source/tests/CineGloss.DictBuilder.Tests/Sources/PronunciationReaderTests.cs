using CineGloss.DictBuilder.Sources;

namespace CineGloss.DictBuilder.Tests.Sources;

public sealed class PronunciationReaderTests
{
    [Fact]
    public void Reads_britfone()
    {
        const string text = """
            WATER, w ˈɔː t ə
            READ(1), ɹ ˈiː d
            READ(2), ɹ ˈɛ d
            """;

        var map = BritfoneReader.Read(new StringReader(text));
        Assert.Equal(["ˈwɔːtə"], map["water"]);
        Assert.Equal(["riːd", "red"], map["read"]);
    }

    [Fact]
    public void Reads_cmudict()
    {
        const string text = """
            ;;; comment
            read R EH1 D
            read(2) R IY1 D
            aalborg AO1 L B AO0 R G # place, danish
            """;

        var map = CmudictReader.Read(new StringReader(text));
        Assert.Equal(["red", "riːd"], map["read"]);
        var aalborg = Assert.Single(map["aalborg"]);
        Assert.DoesNotContain('#', aalborg);
    }
}
