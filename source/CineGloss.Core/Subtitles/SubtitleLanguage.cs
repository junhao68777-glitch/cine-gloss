namespace CineGloss.Core.Subtitles;

public static class SubtitleLanguage
{
    public static bool IsEnglish(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
            return false;
        var trimmed = language.Trim();
        return trimmed.Equals("en", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("eng", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("en-", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsUnknown(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
            return true;
        return language.Trim().Equals("und", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsEnglishOrUnknown(string? language) => IsEnglish(language) || IsUnknown(language);

    public static bool IsChinese(string? language)
    {
        var trimmed = language.AsSpan().Trim();
        return trimmed.Equals("zh", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("chi", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("zho", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("cmn", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("yue", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("zh-", StringComparison.OrdinalIgnoreCase);
    }
}
