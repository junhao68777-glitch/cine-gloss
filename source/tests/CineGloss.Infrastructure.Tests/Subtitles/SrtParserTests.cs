using CineGloss.Infrastructure.Subtitles.Text;

namespace CineGloss.Infrastructure.Tests.Subtitles;

public sealed class SrtParserTests
{
    [Fact]
    public void Parses_index_times_and_multiline_text()
    {
        var cue = Assert.Single(SrtParser.Parse("1\n00:00:02,000 --> 00:00:04,500\nCan you|\nbring it?\n\n"));
        Assert.Equal(TimeSpan.FromSeconds(2), cue.Start);
        Assert.Equal(TimeSpan.FromSeconds(4.5), cue.End);
        Assert.Equal("Can you|\nbring it?", cue.Text);
        Assert.Null(cue.RawAss);
    }

    [Fact]
    public void Accepts_crlf_missing_index_and_dot_separator()
    {
        var cue = Assert.Single(SrtParser.Parse("\r\n00:00:01.5 --> 00:00:02.25\r\nHi\r\n"));
        Assert.Equal(TimeSpan.FromSeconds(1.5), cue.Start);
        Assert.Equal(TimeSpan.FromSeconds(2.25), cue.End);
        Assert.Equal("Hi", cue.Text);
    }

    [Fact]
    public void Keeps_tags_in_text() => Assert.Equal("<i>Hi</i>",
        Assert.Single(SrtParser.Parse("\uFEFF1\n00:00:01,000 --> 00:00:03,000 X1:10\n<i>Hi</i>")).Text);

    [Fact]
    public void Skips_blocks_without_time_line() => Assert.Empty(SrtParser.Parse("1\nInvalid\n\nNo times here."));
}
