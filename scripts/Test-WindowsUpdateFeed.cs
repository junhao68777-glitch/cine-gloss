#:package Velopack@1.2.161
#:property Nullable=enable
#:property ImplicitUsings=enable
#:property PublishAot=false

// 模拟一个已安装的 Windows 版向 GitHub 检查更新，确认安卓版的发布没有影响它。不下载、不安装。
// 用法：dotnet run scripts/Test-WindowsUpdateFeed.cs -- --version 1.4.0
// 输出一行：找到的版本号，或 no update。

using Velopack;
using Velopack.Locators;
using Velopack.Sources;

const string repository = "https://github.com/junhao68777-glitch/cine-gloss";
if (args is not ["--version", var version])
{
    Console.Error.WriteLine("usage: --version <installed version>");
    return 2;
}

var packages = Directory.CreateTempSubdirectory("cinegloss-update-feed-");
try
{
    var locator = new TestVelopackLocator("CineGloss.App", version, packages.FullName, null);
    var manager = new UpdateManager(new GithubSource(repository, accessToken: null, prerelease: false), null, locator);
    var update = await manager.CheckForUpdatesAsync();
    Console.WriteLine(update?.TargetFullRelease.Version.ToString() ?? "no update");
    return 0;
}
finally
{
    packages.Delete(recursive: true);
}
