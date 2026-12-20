using System.Text.RegularExpressions;

namespace CineGloss.App.Android.Diagnostics;

internal static partial class LogRedaction
{
    public static string Redact(string text) => IpAddress().Replace(Url().Replace(text, "<url>"), "<ip>");

    [GeneratedRegex(@"[a-zA-Z][a-zA-Z0-9+.-]*://\S+", RegexOptions.CultureInvariant)]
    private static partial Regex Url();

    [GeneratedRegex(@"\b\d{1,3}(?:\.\d{1,3}){3}\b", RegexOptions.CultureInvariant)]
    private static partial Regex IpAddress();
}
