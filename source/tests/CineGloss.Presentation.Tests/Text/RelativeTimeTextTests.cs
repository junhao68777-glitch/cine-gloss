using CineGloss.Presentation.Text;
using Xunit;

namespace CineGloss.Presentation.Tests.Text;

public sealed class RelativeTimeTextTests
{
    [Theory]
    [InlineData(30, "刚刚")]
    [InlineData(300, "5 分钟前")]
    [InlineData(10_800, "3 小时前")]
    [InlineData(172_800, "12月11日")]
    public void Formats_elapsed_time(int seconds, string expected)
    {
        var now = new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.FromHours(8));
        Assert.Equal(expected, RelativeTimeText.Format(now.AddSeconds(-seconds), now));
    }
}
