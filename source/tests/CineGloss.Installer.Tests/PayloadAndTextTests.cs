using CineGloss.Installer.Core;

namespace CineGloss.Installer.Tests;

public sealed class PayloadAndTextTests : IDisposable
{
    private readonly string dir = TestPaths.NewTempDirectory();

    public void Dispose() => Directory.Delete(dir, recursive: true);

    [Fact]
    public async Task Reads_manifest_and_extracts_setup()
    {
        var setup = Enumerable.Range(0, 3_000_000).Select(i => (byte)i).ToArray();
        var path = PayloadFile.Write(dir, setup, """{"schemaVersion":1,"version":"1.2.0","installedBytes":4096}""");

        var payload = SetupPayload.Read(path);

        Assert.NotNull(payload);
        Assert.Equal(new PayloadManifest(1, "1.2.0", 4096), payload.Manifest);
        Assert.Equal(setup.Length, payload.SetupLength);
        var extracted = Path.Combine(dir, "Setup.exe");
        await payload.ExtractSetupAsync(extracted, CancellationToken.None);
        Assert.Equal(setup, File.ReadAllBytes(extracted));
    }

    [Theory]
    [InlineData("""{"schemaVersion":2,"version":"1.2.0","installedBytes":1}""")]
    [InlineData("""{"schemaVersion":1,"version":"","installedBytes":1}""")]
    [InlineData("not json")]
    public void Rejects_bad_manifest(string manifest)
    {
        Assert.Null(SetupPayload.Read(PayloadFile.Write(dir, [1, 2, 3], manifest)));
    }

    [Fact]
    public void Rejects_file_without_trailer()
    {
        var path = Path.Combine(dir, "plain.exe");
        File.WriteAllBytes(path, new byte[100]);
        Assert.Null(SetupPayload.Read(path));
    }

    [Theory]
    [InlineData(0, "0 MB")]
    [InlineData(150L * 1024 * 1024, "150 MB")]
    [InlineData(1023L * 1024 * 1024, "1023 MB")]
    [InlineData(1024L * 1024 * 1024, "1 GB")]
    [InlineData(1536L * 1024 * 1024, "1.5 GB")]
    [InlineData(812L * 1024 * 1024 * 1024, "812 GB")]
    public void Formats_sizes(long bytes, string text)
    {
        Assert.Equal(text, InstallerText.Size(bytes));
    }

    [Fact]
    public void Describes_errors()
    {
        Assert.Equal("磁盘空间不足", InstallerText.Describe(new IOException("x", unchecked((int)0x80070070))));
        Assert.Equal("有文件正被其他程序使用", InstallerText.Describe(new IOException("x", unchecked((int)0x80070020))));
        Assert.Equal("没有访问权限", InstallerText.Describe(new UnauthorizedAccessException("x")));
        Assert.Equal("Something broke", InstallerText.Describe(new InvalidOperationException("Something broke.")));
    }

    [Fact]
    public void Parses_arguments()
    {
        Assert.Equal(new InstallerArguments(Silent: true, InstallTo: @"D:\X", NoDesktopShortcut: true, KeepLegacyData: true,
                LogFile: "a.log", LegacyDataDir: @"E:\old"),
            InstallerArguments.Parse(["--silent", "--installto", @"D:\X", "--no-desktop-shortcut", "--keep-legacy-data",
                "--log", "a.log", "--legacy-data-dir", @"E:\old"]));
        Assert.Equal(new InstallerArguments(), InstallerArguments.Parse([]));
        Assert.Null(InstallerArguments.Parse(["--installto"]));
        Assert.Null(InstallerArguments.Parse(["--bogus"]));
    }
}
