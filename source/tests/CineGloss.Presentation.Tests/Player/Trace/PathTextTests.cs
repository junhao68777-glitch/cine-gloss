using CineGloss.Presentation.Player.Translation.Trace;
using Xunit;

namespace CineGloss.Presentation.Tests.Player.Trace;

public sealed class PathTextTests
{
    [Fact]
    public void Ellipsize_middle()
    {
        Assert.Equal("short.gz", PathText.EllipsizeMiddle("short.gz", 20));

        const string longPath = @"E:\CineGloss\data\Cache\request-traces\batches\12345\67890.json.gz";
        var shortened = PathText.EllipsizeMiddle(longPath, 30);
        Assert.Equal(30, shortened.Length);
        Assert.Contains('…', shortened);
        Assert.StartsWith(@"E:\CineGloss\", shortened);
        Assert.EndsWith("67890.json.gz", shortened);
    }
}
