using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Tests.Subtitles;

public sealed class CueTextTests
{
    [Fact]
    public void ForDisplay_strips_tags()
    {
        Assert.Equal("Hi you", CueText.ForDisplay("<i>Hi</i> <font color=\"red\">you</font>"));
        Assert.Equal("Top", CueText.ForDisplay(@"{\an8}Top"));
    }
}
