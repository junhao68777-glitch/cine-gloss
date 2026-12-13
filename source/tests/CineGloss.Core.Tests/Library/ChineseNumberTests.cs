using CineGloss.Core.Library;
using Xunit;

namespace CineGloss.Core.Tests.Library;

public sealed class ChineseNumberTests
{
    [Theory]
    [InlineData("一", 1)]
    [InlineData("两", 2)]
    [InlineData("十", 10)]
    [InlineData("十二", 12)]
    [InlineData("二十", 20)]
    [InlineData("二十三", 23)]
    [InlineData("九十九", 99)]
    [InlineData("12", 12)]
    public void Parses(string text, int expected) => Assert.Equal(expected, ChineseNumber.Parse(text));

    [Theory]
    [InlineData("")]
    [InlineData("零")]
    [InlineData("〇")]
    [InlineData("十十")]
    [InlineData("一百")]
    [InlineData("二三")]
    public void Rejects(string text) => Assert.Null(ChineseNumber.Parse(text));
}
