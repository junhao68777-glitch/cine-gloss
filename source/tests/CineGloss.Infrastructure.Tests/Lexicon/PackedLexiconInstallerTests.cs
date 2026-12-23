using System.IO.Compression;
using System.Security.Cryptography;
using CineGloss.Infrastructure.Lexicon;

namespace CineGloss.Infrastructure.Tests.Lexicon;

public sealed class PackedLexiconInstallerTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "cinegloss-packed-dict-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    private static (byte[] Raw, byte[] Compressed, PackedLexiconInfo Info) CreatePayload(int size = 8 * 1024)
    {
        var raw = new byte[size];
        RandomNumberGenerator.Fill(raw);
        using var ms = new MemoryStream();
        using (var gzip = new GZipStream(ms, CompressionLevel.SmallestSize, leaveOpen: true))
            gzip.Write(raw);
        var hash = Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant();
        return (raw, ms.ToArray(), new PackedLexiconInfo(raw.Length, hash));
    }

    [Fact]
    public async Task Installs_then_skips()
    {
        var (raw, compressed, info) = CreatePayload();
        var opened = 0;

        var first = await PackedLexiconInstaller.InstallAsync(
            info, () => { opened++; return new MemoryStream(compressed); },
            directory, () => info.Bytes + PackedLexiconInstaller.FreeSpaceMarginBytes, TestContext.Current.CancellationToken);

        Assert.Equal(PackedLexiconResult.Installed, first);
        Assert.Equal(1, opened);
        var target = Path.Combine(directory, info.FileName);
        Assert.True(File.Exists(target));
        Assert.Equal(raw, await File.ReadAllBytesAsync(target, TestContext.Current.CancellationToken));

        var second = await PackedLexiconInstaller.InstallAsync(
            info, () => { opened++; return new MemoryStream(compressed); },
            directory, () => 0, TestContext.Current.CancellationToken);

        Assert.Equal(PackedLexiconResult.AlreadyInstalled, second);
        Assert.Equal(1, opened);
    }

    [Fact]
    public async Task Recovers_from_interrupted_install()
    {
        var (_, compressed, info) = CreatePayload();
        Directory.CreateDirectory(directory);
        await File.WriteAllBytesAsync(Path.Combine(directory, info.FileName + ".part"), [1, 2, 3, 4], TestContext.Current.CancellationToken);

        var result = await PackedLexiconInstaller.InstallAsync(
            info, () => new MemoryStream(compressed),
            directory, () => info.Bytes + PackedLexiconInstaller.FreeSpaceMarginBytes, TestContext.Current.CancellationToken);

        Assert.Equal(PackedLexiconResult.Installed, result);
        Assert.Equal([info.FileName], Directory.GetFiles(directory).Select(Path.GetFileName));
    }

    [Fact]
    public async Task New_content_replaces_old_file()
    {
        var (_, compressed, info) = CreatePayload();
        Directory.CreateDirectory(directory);
        var oldPath = Path.Combine(directory, "dict-00000000.db");
        await File.WriteAllBytesAsync(oldPath, [9, 8, 7], TestContext.Current.CancellationToken);

        var result = await PackedLexiconInstaller.InstallAsync(
            info, () => new MemoryStream(compressed),
            directory, () => info.Bytes + PackedLexiconInstaller.FreeSpaceMarginBytes, TestContext.Current.CancellationToken);

        Assert.Equal(PackedLexiconResult.Installed, result);
        Assert.False(File.Exists(oldPath));
        Assert.True(File.Exists(Path.Combine(directory, info.FileName)));
    }

    [Fact]
    public async Task Corrupt_data_leaves_nothing()
    {
        var (_, compressed, info) = CreatePayload();
        var wrongInfo = info with { Sha256 = new string('a', 64) };

        var wrongHash = await PackedLexiconInstaller.InstallAsync(
            wrongInfo, () => new MemoryStream(compressed),
            directory, () => info.Bytes + PackedLexiconInstaller.FreeSpaceMarginBytes, TestContext.Current.CancellationToken);

        Assert.Equal(PackedLexiconResult.Corrupt, wrongHash);
        Assert.Empty(Directory.GetFiles(directory));

        var truncated = compressed[..(compressed.Length / 2)];
        var truncatedResult = await PackedLexiconInstaller.InstallAsync(
            info, () => new MemoryStream(truncated),
            directory, () => info.Bytes + PackedLexiconInstaller.FreeSpaceMarginBytes, TestContext.Current.CancellationToken);

        Assert.Equal(PackedLexiconResult.Corrupt, truncatedResult);
        Assert.Empty(Directory.GetFiles(directory));
    }

    [Fact]
    public async Task Not_enough_space_does_not_write()
    {
        var (_, compressed, info) = CreatePayload();
        var opened = 0;

        var result = await PackedLexiconInstaller.InstallAsync(
            info, () => { opened++; return new MemoryStream(compressed); },
            directory, () => info.Bytes + PackedLexiconInstaller.FreeSpaceMarginBytes - 1, TestContext.Current.CancellationToken);

        Assert.Equal(PackedLexiconResult.NotEnoughSpace, result);
        Assert.Equal(0, opened);
        Assert.Empty(Directory.GetFiles(directory));
    }
}
