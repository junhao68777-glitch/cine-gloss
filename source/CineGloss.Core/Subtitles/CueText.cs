using System.Text.RegularExpressions;

namespace CineGloss.Core.Subtitles;

public static partial class CueText
{
    [GeneratedRegex(@"<[^<>]*>|\{[^{}]*\}", RegexOptions.CultureInvariant)]
    private static partial Regex TagOrOverride();

    public static string ForDisplay(string text)
    {
        if (string.IsNullOrEmpty(text))
            return "";
        return TagOrOverride().Replace(text, "").Trim();
    }
}
