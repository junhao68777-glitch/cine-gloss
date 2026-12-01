using System.Text.RegularExpressions;

namespace CineGloss.Core.Translation.Validation;

public static partial class MarkupTokens
{
    [GeneratedRegex(@"</?(?:i|b|u)>|\{\\[ib][01]\}", RegexOptions.CultureInvariant)]
    private static partial Regex TokenPattern();

    public static IReadOnlyList<string> Of(string text)
    {
        if (string.IsNullOrEmpty(text))
            return [];

        var matches = TokenPattern().Matches(text);
        if (matches.Count == 0)
            return [];

        var tokens = new string[matches.Count];
        for (var i = 0; i < matches.Count; i++)
            tokens[i] = matches[i].Value;
        return tokens;
    }

    public static string Strip(string text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        return TokenPattern().Replace(text, string.Empty);
    }
}
