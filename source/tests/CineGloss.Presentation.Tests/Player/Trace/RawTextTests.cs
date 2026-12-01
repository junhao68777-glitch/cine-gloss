using CineGloss.Presentation.Player.Translation.Trace;
using Xunit;

namespace CineGloss.Presentation.Tests.Player.Trace;

public sealed class RawTextTests
{
    private static string LineText(CodeLine line) => string.Concat(line.Spans.Select(s => s.Text));

    [Fact]
    public void Request_truncates_system_and_expands_user()
    {
        var rec = TraceSamples.Success();
        var expanded = RawText.Request(rec, expandUser: true);
        var collapsed = RawText.Request(rec, expandUser: false);

        Assert.Equal(CodeKind.Header, expanded[0].Spans[0].Kind);
        Assert.StartsWith("POST https://", expanded[0].Spans[0].Text);

        var authLine = Assert.Single(expanded, l => LineText(l).StartsWith("Authorization: Bearer "));
        Assert.Contains(authLine.Spans, s => s.Kind == CodeKind.Redacted && s.Text == "sk-••••（记录里不保存）");

        var expectedPreview = new string('S', 200) + "……（系统规则全文 500 字符，见“原文与译文”页）";
        Assert.Contains(expanded, l => LineText(l).Contains(expectedPreview));

        Assert.Contains(expanded, l => LineText(l).Trim() == "\"items\": [");
        Assert.DoesNotContain(collapsed, l => LineText(l).Trim() == "\"items\": [");

        Assert.Equal(rec.Request!.Body, RawText.CopyRequest(rec));
    }

    [Fact]
    public void Stream_lines_have_time_prefix()
    {
        var rec = TraceSamples.Success();
        var streamLines = RawText.Response(rec, stream: true);
        Assert.Equal(CodeKind.Time, streamLines[0].Spans[0].Kind);
        Assert.Equal("+1.21s ", streamLines[0].Spans[0].Text);
        Assert.Equal("data: ", streamLines[0].Spans[1].Text);

        var jsonLines = RawText.Response(rec, stream: false);
        Assert.Equal(CodeKind.Comment, jsonLines[0].Spans[0].Kind);
        Assert.Equal("// 把流里各段 content 拼起来，就是模型输出的完整 JSON", jsonLines[0].Spans[0].Text);

        var broken = rec with { Response = rec.Response! with { Content = "not json\nline2" } };
        var brokenLines = RawText.Response(broken, stream: false);
        Assert.Equal("// 不是完整的 JSON，原样显示", brokenLines[0].Spans[0].Text);
        Assert.Equal("not json", LineText(brokenLines[1]));
        Assert.Equal("line2", LineText(brokenLines[2]));

        var err = TraceSamples.Http429();
        foreach (var mode in new[] { false, true })
        {
            var errLines = RawText.Response(err, stream: mode);
            Assert.Equal("HTTP 429", LineText(errLines[0]));
            Assert.Contains(errLines, l => LineText(l).Contains("Retry-After: 3"));
            Assert.Contains(errLines, l => LineText(l).Contains("rate limit"));
        }
    }
}
