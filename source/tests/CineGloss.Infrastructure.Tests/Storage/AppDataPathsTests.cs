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
        Assert.Equal(@"E:\x\data\Cache\request-traces", paths.RequestTracesDirectory);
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
            Assert.True(Directory.Exists(paths.RequestTracesDirectory));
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Install_root_puts_data_in_its_data_folder(bool portable)
    {
        var paths = AppDataPaths.Resolve(_ => null, @"C:\Users\u\AppData\Local", new InstallRoot(@"D:\CineGloss", portable));
        Assert.Equal(@"D:\CineGloss\data", paths.Root);
    }

    [Fact]
    public void Environment_variable_wins_over_install_root()
    {
        var paths = AppDataPaths.Resolve(_ => @"E:\x\data", @"C:\L", new InstallRoot(@"D:\CineGloss", false));
        Assert.Equal(@"E:\x\data", paths.Root);
    }

    [Fact]
    public void Installed_build_moves_legacy_data_into_install_root()
    {
        var dir = TestPaths.NewTempDirectory();
        try
        {
            var local = Path.Combine(dir, "local");
            WriteFile(Path.Combine(local, "CineGloss", "Data", "cinegloss.db"), "db");
            var root = Path.Combine(dir, "app");
            Directory.CreateDirectory(root);

            var paths = AppDataPaths.ResolveAndMigrate(_ => null, local, new InstallRoot(root, false), out var migration);

            Assert.Equal(LegacyMigration.Moved, migration);
            Assert.Equal(Path.Combine(root, "data"), paths.Root);
            Assert.Equal("db", File.ReadAllText(paths.DatabaseFile));
            Assert.False(Directory.Exists(Path.Combine(local, "CineGloss")));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Existing_install_data_is_kept_and_legacy_left_alone()
    {
        var dir = TestPaths.NewTempDirectory();
        try
        {
            var local = Path.Combine(dir, "local");
            WriteFile(Path.Combine(local, "CineGloss", "old.txt"), "old");
            var root = Path.Combine(dir, "app");
            Directory.CreateDirectory(Path.Combine(root, "data"));

            var paths = AppDataPaths.ResolveAndMigrate(_ => null, local, new InstallRoot(root, false), out var migration);

            Assert.Equal(LegacyMigration.NotNeeded, migration);
            Assert.Equal(Path.Combine(root, "data"), paths.Root);
            Assert.True(File.Exists(Path.Combine(local, "CineGloss", "old.txt")));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Portable_build_does_not_move_legacy_data()
    {
        var dir = TestPaths.NewTempDirectory();
        try
        {
            var local = Path.Combine(dir, "local");
            WriteFile(Path.Combine(local, "CineGloss", "old.txt"), "old");
            var root = Path.Combine(dir, "portable");
            Directory.CreateDirectory(root);

            var paths = AppDataPaths.ResolveAndMigrate(_ => null, local, new InstallRoot(root, true), out var migration);

            Assert.Equal(LegacyMigration.NotNeeded, migration);
            Assert.Equal(Path.Combine(root, "data"), paths.Root);
            Assert.True(File.Exists(Path.Combine(local, "CineGloss", "old.txt")));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Failed_move_keeps_using_legacy_folder()
    {
        var dir = TestPaths.NewTempDirectory();
        try
        {
            var local = Path.Combine(dir, "local");
            var locked = Path.Combine(local, "CineGloss", "Data", "cinegloss.db");
            WriteFile(locked, "db");
            var root = Path.Combine(dir, "app");
            Directory.CreateDirectory(root);

            AppDataPaths paths;
            LegacyMigration migration;
            using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
                paths = AppDataPaths.ResolveAndMigrate(_ => null, local, new InstallRoot(root, false), out migration);

            Assert.Equal(LegacyMigration.Failed, migration);
            Assert.Equal(Path.Combine(local, "CineGloss"), paths.Root);
            Assert.False(Directory.Exists(Path.Combine(root, "data")));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    private static void WriteFile(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}
