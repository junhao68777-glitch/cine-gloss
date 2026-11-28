using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Tests.Subtitles;

public sealed class AssTextTests
{
    [Theory]
    [InlineData(@"{\i1}Hi{\i0}\Nthere\hyou", "Hi\nthere you")]
    [InlineData(@"{\p1}m 0 0 l 10 0{\p0}Text", "Text")]
    [InlineData(@"a\nb", "a\nb")]
    [InlineData("a\r\nb\rc", "a\nb\nc")]
    public void Converts_to_plain_text(string input, string output) => Assert.Equal(output, AssText.ToPlainText(input));

    [Fact]
    public void Formats_time_to_truncated_centiseconds() =>
        Assert.Equal("1:02:03.45", AssText.FormatTime(new TimeSpan(0, 1, 2, 3, 456)));

    [Fact]
    public void Formats_dialogue_without_losing_text_commas() =>
        Assert.Equal("Dialogue: 0,0:00:02.00,0:00:04.00,Default,,0,0,0,,Hi, you",
            AssText.FormatDialogue("0", TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4),
                "Default", "", "0", "0", "0", "", "Hi, you"));
}
