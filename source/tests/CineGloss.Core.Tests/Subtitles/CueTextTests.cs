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

    [Fact]
    public void Segment_splits_words_and_line_breaks()
    {
        var segments = CueText.Segment("Don't stop—now!\nOK");
        Assert.Equal(
        [
            new TextSegment("Don't", TextSegmentKind.Word),
            new TextSegment(" ", TextSegmentKind.Other),
            new TextSegment("stop", TextSegmentKind.Word),
            new TextSegment("—", TextSegmentKind.Other),
            new TextSegment("now", TextSegmentKind.Word),
            new TextSegment("!", TextSegmentKind.Other),
            new TextSegment("\n", TextSegmentKind.LineBreak),
            new TextSegment("OK", TextSegmentKind.Word),
        ], segments);
    }
}
