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

    [Fact]
    public void Segment_treats_digit_chunks_as_other()
    {
        var segments = CueText.Segment("Room 101 at 4th");
        Assert.Equal(
        [
            new TextSegment("Room", TextSegmentKind.Word),
            new TextSegment(" 101 ", TextSegmentKind.Other),
            new TextSegment("at", TextSegmentKind.Word),
            new TextSegment(" 4th", TextSegmentKind.Other),
        ], segments);
    }

    [Fact]
    public void Join_merges_single_speaker_lines() =>
        Assert.Equal("People used to bet against me when I fought in the pits.",
            CueText.JoinDisplayLines("People used to bet against me\nwhen I fought in the pits."));

    [Fact]
    public void Join_keeps_dialogue_lines()
    {
        Assert.Equal("-Look out!\n-Fire! Fire!", CueText.JoinDisplayLines("-Look out!\n-Fire! Fire!"));
        Assert.Equal("-The way ahead is clear.\n-We ride.", CueText.JoinDisplayLines("-The way ahead\nis clear.\n-We ride."));
    }

    [Fact]
    public void Join_single_dash_line_is_not_dialogue() =>
        Assert.Equal("- I know what you did.", CueText.JoinDisplayLines("- I know\nwhat you did."));

    [Fact]
    public void Join_merges_chinese_without_space()
    {
        Assert.Equal("人们以前常赌我输，那时我在斗技场打斗。", CueText.JoinDisplayLines("人们以前常赌我输，\n那时我在斗技场打斗。"));
        Assert.Equal("琼恩 Snow", CueText.JoinDisplayLines("琼恩\nSnow"));
    }

    [Fact]
    public void Join_trims_and_drops_blank_lines()
    {
        Assert.Equal("a b", CueText.JoinDisplayLines("  a  \n\n  b "));
        Assert.Equal("", CueText.JoinDisplayLines(""));
    }

    [Theory]
    [InlineData("People used to bet against me\nwhen I fought in the pits.")]
    [InlineData("-Look out!\n-Fire! Fire!")]
    [InlineData("-The way ahead\nis clear.\n-We ride.")]
    [InlineData("- I know\nwhat you did.")]
    [InlineData("  a  \n\n  b ")]
    public void Join_keeps_word_sequence(string text)
    {
        static string[] Words(string t) =>
            CueText.Segment(t).Where(s => s.Kind == TextSegmentKind.Word).Select(s => s.Text).ToArray();
        Assert.Equal(Words(text), Words(CueText.JoinDisplayLines(text)));
    }
}
