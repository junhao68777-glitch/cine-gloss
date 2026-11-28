using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Tests.Subtitles;

public sealed class SubtitleLanguageTests
{
    [Theory]
    [InlineData("eng", true)]
    [InlineData("en", true)]
    [InlineData("EN-us", true)]
    [InlineData("chi", false)]
    [InlineData(null, false)]
    [InlineData("", false)]
    public void IsEnglish_checks_code(string? language, bool expected) =>
        Assert.Equal(expected, SubtitleLanguage.IsEnglish(language));

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("und", true)]
    [InlineData("UND", true)]
    [InlineData("eng", false)]
    public void IsUnknown_checks_code(string? language, bool expected) =>
        Assert.Equal(expected, SubtitleLanguage.IsUnknown(language));
}
