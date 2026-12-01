using CineGloss.Presentation.Player.Translation.Trace;
using Xunit;

namespace CineGloss.Presentation.Tests.Player.Trace;

public sealed class JsonHighlighterTests
{
    [Fact]
    public void Classifies_five_kinds()
    {
        const string input = "  \"id\": 12, \"ok\": true, \"t\": \"a\\\"b\", \"n\": null,";
        var line = JsonHighlighter.Line(input);

        Assert.Equal(input, string.Concat(line.Spans.Select(s => s.Text)));
        Assert.Equal(CodeKind.Plain, line.Spans[0].Kind);
        Assert.Equal("  ", line.Spans[0].Text);
        Assert.Equal(CodeKind.Key, line.Spans[1].Kind);
        Assert.Equal("\"id\"", line.Spans[1].Text);
        Assert.Equal(CodeKind.Punct, line.Spans[2].Kind);
        Assert.Equal(":", line.Spans[2].Text);
        Assert.Contains(line.Spans, s => s.Kind == CodeKind.Number && s.Text == "12");
        Assert.Contains(line.Spans, s => s.Kind == CodeKind.Literal && s.Text == "true");
        Assert.Contains(line.Spans, s => s.Kind == CodeKind.String && s.Text == "\"a\\\"b\"");
        Assert.Contains(line.Spans, s => s.Kind == CodeKind.Literal && s.Text == "null");
    }
}
