using CineGloss.Infrastructure.Subtitles.Text;

namespace CineGloss.Infrastructure.Tests.Subtitles;

public sealed class AssFileParserTests
{
    [Fact]
    public void Uses_format_line_field_order()
    {
        var cue = Assert.Single(AssFileParser.Parse("[events]\nFormat: Start, Layer, End, Style, Actor, MarginL, MarginR, MarginV, Effect, Text\n" +
            "Dialogue: 0:00:02.00,0,0:00:04.00,Default,Speaker,0,0,0,,Hi"));
        Assert.Equal(TimeSpan.FromSeconds(2), cue.Start);
        Assert.Equal("Dialogue: 0,0:00:02.00,0:00:04.00,Default,Speaker,0,0,0,,Hi", cue.RawAss);
    }

    [Fact]
    public void Skips_comments_and_other_sections()
    {
        const string fields = " 0,0:00:02.00,0:00:04.00,Default,,0,0,0,,Hi";
        Assert.Single(AssFileParser.Parse($"[Script Info]\nDialogue:{fields}\n[Events]\nComment:{fields}\nDialogue:{fields}"));
    }

    [Fact]
    public void Text_field_keeps_commas() => Assert.Equal("Hi, you", Assert.Single(
        AssFileParser.Parse("[Events]\nDialogue: 0,0:00:02.00,0:00:04.00,Default,,0,0,0,,Hi, you")).Text);

    [Fact]
    public void Builds_raw_dialogue_line()
    {
        const string raw = @"Dialogue: 0,0:00:02.00,0:00:04.00,Default,,0,0,0,,{\i1}Hi{\i0}\Nyou";
        var cue = Assert.Single(AssFileParser.Parse($"[Events]\n{raw}"));
        Assert.Equal(raw, cue.RawAss);
        Assert.Equal("Hi\nyou", cue.Text);
    }
}
