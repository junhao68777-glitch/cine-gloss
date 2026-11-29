using CineGloss.Core.Abstractions;
using CineGloss.Presentation.Settings;
using Xunit;

namespace CineGloss.Presentation.Tests.Settings;

public sealed class AboutViewModelTests
{
    [Fact]
    public void Version_text_for_release_and_dev()
    {
        var notInstalled = new UpdateViewModelTests.FakeUpdater { Support = UpdateSupport.NotInstalled, CurrentVersion = null };
        var release = new AboutViewModel("1.0.0", notInstalled);
        Assert.Equal("CineGloss 1.0.0", release.VersionText);
        Assert.Equal("开发版不检查更新", release.UpdateRowText);

        var dev = new AboutViewModel("0.0.0-dev", notInstalled);
        Assert.Equal("CineGloss 开发版", dev.VersionText);
        Assert.Equal("开发版不检查更新", dev.UpdateRowText);
    }

    [Fact]
    public void Version_text_for_installed_portable_and_dev()
    {
        var installed = new UpdateViewModelTests.FakeUpdater { Support = UpdateSupport.Installed, CurrentVersion = "0.8.0-local.1" };
        var vmInstalled = new AboutViewModel("0.8.0-local.1", installed);
        Assert.Equal("CineGloss 0.8.0-local.1", vmInstalled.VersionText);
        Assert.Equal(string.Empty, vmInstalled.UpdateRowText);

        var portable = new UpdateViewModelTests.FakeUpdater { Support = UpdateSupport.Portable, CurrentVersion = "0.8.0-local.1" };
        var vmPortable = new AboutViewModel("0.8.0-local.1", portable);
        Assert.Equal("CineGloss 0.8.0-local.1（便携版）", vmPortable.VersionText);
        Assert.Equal("便携版不自动更新，请到 GitHub 发布页下载新版本", vmPortable.UpdateRowText);

        var dev = new UpdateViewModelTests.FakeUpdater { Support = UpdateSupport.NotInstalled, CurrentVersion = null };
        var vmDev = new AboutViewModel("0.0.0-dev", dev);
        Assert.Equal("CineGloss 开发版", vmDev.VersionText);
        Assert.Equal("开发版不检查更新", vmDev.UpdateRowText);
    }
}
