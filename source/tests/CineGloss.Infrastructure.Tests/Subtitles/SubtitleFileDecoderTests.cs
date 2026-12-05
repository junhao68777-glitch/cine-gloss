using System.Text;
using CineGloss.Infrastructure.Subtitles.Text;

namespace CineGloss.Infrastructure.Tests.Subtitles;

public sealed class SubtitleFileDecoderTests
{
    [Fact]
    public void Decodes_utf8_bom_utf16_le_utf8_and_windows_1252()
    {
        var utf8Bom = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes("café")).ToArray();
        var utf16Le = new byte[] { 0xFF, 0xFE }.Concat(Encoding.Unicode.GetBytes("café")).ToArray();
        var utf8NoBom = Encoding.UTF8.GetBytes("café");
        var cp1252 = new byte[] { 0x63, 0x61, 0x66, 0xE9 };

        Assert.Equal("café", SubtitleFileDecoder.Decode(utf8Bom));
        Assert.Equal("café", SubtitleFileDecoder.Decode(utf16Le));
        Assert.Equal("café", SubtitleFileDecoder.Decode(utf8NoBom));
        Assert.Equal("café", SubtitleFileDecoder.Decode(cp1252));
    }

    [Fact]
    public void Decodes_gb18030_chinese_srt() => AssertRoundTrip(54936, "前面有人，我们得停下。");

    [Fact]
    public void Decodes_big5_chinese_srt() => AssertRoundTrip(950, "天黑以前，我們要走到橋那頭。");

    [Fact]
    public void Accented_english_stays_windows_1252() => AssertRoundTrip(1252, "Caf\u00e9 au lait");

    private static void AssertRoundTrip(int codePage, string cue)
    {
        var srt = $"1\r\n00:00:01,000 --> 00:00:02,000\r\n{cue}\r\n";
        var bytes = CodePagesEncodingProvider.Instance.GetEncoding(codePage)!.GetBytes(srt);

        Assert.Equal(srt, SubtitleFileDecoder.Decode(bytes));
    }
}
