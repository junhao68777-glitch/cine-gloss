using CineGloss.Presentation.Settings;
using Xunit;

namespace CineGloss.Presentation.Tests.Settings;

public sealed class AboutViewModelTests
{
    [Fact]
    public void Version_text_for_release_and_dev()
    {
        var release = new AboutViewModel("1.0.0");
        Assert.Equal("CineGloss 1.0.0", release.VersionText);
        Assert.Equal(string.Empty, release.UpdateRowText);

        var dev = new AboutViewModel("0.0.0-dev");
        Assert.Equal("CineGloss 开发版", dev.VersionText);
        Assert.Equal("开发版不检查更新", dev.UpdateRowText);
    }
}
