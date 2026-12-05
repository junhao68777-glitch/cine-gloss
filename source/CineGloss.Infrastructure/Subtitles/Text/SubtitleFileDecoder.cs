using System.Text;
using CineGloss.Core.Subtitles;

namespace CineGloss.Infrastructure.Subtitles.Text;

public static class SubtitleFileDecoder
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly Encoding? StrictGb18030 = StrictCodePage(54936);
    private static readonly Encoding? StrictBig5 = StrictCodePage(950);
    private static readonly Encoding Windows1252 = CodePagesEncodingProvider.Instance.GetEncoding(1252)
        ?? Encoding.Latin1;

    public static string Decode(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);

        var utf8 = TryDecode(StrictUtf8, bytes);
        if (utf8 is not null)
            return utf8;

        var gb18030 = TryDecode(StrictGb18030, bytes);
        var big5 = TryDecode(StrictBig5, bytes);
        var gbRatio = CjkRatio(gb18030);
        var big5Ratio = CjkRatio(big5);
        if (gbRatio >= 0.3 || big5Ratio >= 0.3)
            return gbRatio >= big5Ratio ? gb18030! : big5!;

        return Windows1252.GetString(bytes);
    }

    private static Encoding? StrictCodePage(int codePage) => CodePagesEncodingProvider.Instance.GetEncoding(
        codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);

    private static string? TryDecode(Encoding? encoding, byte[] bytes)
    {
        try { return encoding?.GetString(bytes); }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    private static double CjkRatio(string? text)
    {
        if (text is null)
            return 0;

        var cjk = 0;
        var nonAscii = 0;
        foreach (var ch in text)
        {
            if (char.IsAscii(ch) || char.IsWhiteSpace(ch))
                continue;
            nonAscii++;
            if (CueContentStats.IsCjk(ch))
                cjk++;
        }

        return nonAscii > 0 ? (double)cjk / nonAscii : 0;
    }
}
