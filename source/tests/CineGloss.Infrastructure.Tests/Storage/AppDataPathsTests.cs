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
