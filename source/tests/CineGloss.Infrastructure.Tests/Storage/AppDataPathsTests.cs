using CineGloss.Infrastructure.Storage;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Storage;

public sealed class AppDataPathsTests
{
    [Fact]
    public void Environment_variable_overrides_default()
    {
        var paths = AppDataPaths.Resolve(name => name == "CINEGLOSS_DATA_DIR" ? @"E:\x\data" : null,
            @"C:\Users\u\AppData\Local");
        Assert.Equal(@"E:\x\data", paths.Root);
        Assert.Equal(@"E:\x\data\Data\cinegloss.db", paths.DatabaseFile);
        Assert.Equal(@"E:\x\data\Settings\settings.json", paths.SettingsFile);
        Assert.Equal(@"E:\x\data\Logs", paths.LogsDirectory);
        Assert.Equal(@"E:\x\data\Cache\posters", paths.PostersDirectory);
        Assert.Equal(@"E:\x\data\Cache\frames", paths.FramesDirectory);
    }

    [Fact]
    public void EnsureCreated_creates_cache_directories()
    {
        var dir = TestPaths.NewTempDirectory();
        try
        {
            var paths = new AppDataPaths(dir);
            paths.EnsureCreated();
            Assert.True(Directory.Exists(paths.PostersDirectory));
            Assert.True(Directory.Exists(paths.FramesDirectory));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Default_is_local_app_data_cinegloss(string? environmentValue)
    {
        var paths = AppDataPaths.Resolve(_ => environmentValue, @"C:\Users\u\AppData\Local");
        Assert.Equal(@"C:\Users\u\AppData\Local\CineGloss", paths.Root);
    }
}
