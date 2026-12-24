using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Infrastructure.Library;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using System.Diagnostics;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Library;

public sealed class LibraryScannerTests : IDisposable
{
    private static readonly DateTimeOffset BaseTime = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
    private readonly string directory = TestPaths.NewTempDirectory();
    private readonly SqliteDatabase database;
    private readonly SqliteLibraryRepository repository;
    private readonly CountingIdentifier identifier = new(new FileNameMediaIdentifier());
    private readonly FixedClock clock = new(BaseTime);

    public LibraryScannerTests()
    {
        database = new SqliteDatabase(Path.Combine(directory, "scanner.db"));
        repository = new SqliteLibraryRepository(database);
    }

    [Fact]
    public async Task Scan_indexes_mkv_and_mp4_recursively()
    {
        var mediaDir = Path.Combine(directory, "media");
        WriteFile(Path.Combine(mediaDir, "a.MKV"), BaseTime);
        WriteFile(Path.Combine(mediaDir, "sub", "b.mp4"), BaseTime);
        WriteFile(Path.Combine(mediaDir, "c.avi"), BaseTime);
        WriteFile(Path.Combine(mediaDir, "d.txt"), BaseTime);

        var root = repository.AddRoot(mediaDir, BaseTime);
        var scanner = new LibraryScanner(repository, identifier, clock, SystemLocalFileAccess.Instance);
        var result = await scanner.ScanAsync(root, null, CancellationToken.None);

        Assert.False(result.WasOffline);
        Assert.Equal(2, result.Applied.Added);
        var files = repository.ListFiles(root.Id);
        Assert.Equal(2, files.Count);
        Assert.Contains(files, f => f.Path.EndsWith("a.MKV", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(files, f => f.Path.EndsWith("b.mp4", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Reports_checked_files()
    {
        var mediaDir = Path.Combine(directory, "progress");
        for (var index = 0; index < 250; index++)
            WriteFile(Path.Combine(mediaDir, $"{index}{(index < 3 ? ".mkv" : ".txt")}"), BaseTime);
        var root = repository.AddRoot(mediaDir, BaseTime);
        var scanner = new LibraryScanner(repository, identifier, clock, SystemLocalFileAccess.Instance);
        var progress = new List<int>();

        var result = await scanner.ScanAsync(root, new RecordingProgress(progress), TestContext.Current.CancellationToken);

        Assert.Equal([100, 200, 250], progress);
        Assert.Equal(3, result.Applied.Added);
    }

    private sealed class RecordingProgress(List<int> values) : IProgress<int>
    {
        public void Report(int value) => values.Add(value);
    }

    [Fact]
    public async Task Rescan_processes_only_new_and_changed_files()
    {
        var mediaDir = Path.Combine(directory, "media");
        var fileA = Path.Combine(mediaDir, "Alpha.2020.mkv");
        var fileB = Path.Combine(mediaDir, "Beta.2021.mp4");
        WriteFile(fileA, BaseTime);
        WriteFile(fileB, BaseTime);

        var root = repository.AddRoot(mediaDir, BaseTime);
        var scanner = new LibraryScanner(repository, identifier, clock, SystemLocalFileAccess.Instance);

        await scanner.ScanAsync(root, null, CancellationToken.None);
        Assert.Equal(2, identifier.CallCount);

        await scanner.ScanAsync(root, null, CancellationToken.None);
        Assert.Equal(2, identifier.CallCount);

        File.SetLastWriteTimeUtc(fileA, BaseTime.AddMinutes(5).UtcDateTime);
        await scanner.ScanAsync(root, null, CancellationToken.None);
        Assert.Equal(3, identifier.CallCount);
    }

    [Fact]
    public async Task Offline_root_keeps_index()
    {
        var mediaDir = Path.Combine(directory, "media");
        var renamedDir = Path.Combine(directory, "media-offline");
        WriteFile(Path.Combine(mediaDir, "Alpha.2020.mkv"), BaseTime);

        var root = repository.AddRoot(mediaDir, BaseTime);
        var scanner = new LibraryScanner(repository, identifier, clock, SystemLocalFileAccess.Instance);
        await scanner.ScanAsync(root, null, CancellationToken.None);

        Directory.Move(mediaDir, renamedDir);
        var result = await scanner.ScanAsync(root, null, CancellationToken.None);

        Assert.True(result.WasOffline);
        var file = Assert.Single(repository.ListFiles(root.Id));
        Assert.False(file.IsMissing);
    }

    [Fact]
    public async Task Deleted_file_is_marked_missing()
    {
        var mediaDir = Path.Combine(directory, "media");
        var fileA = Path.Combine(mediaDir, "Alpha.2020.mkv");
        var fileB = Path.Combine(mediaDir, "Beta.2021.mp4");
        WriteFile(fileA, BaseTime);
        WriteFile(fileB, BaseTime);

        var root = repository.AddRoot(mediaDir, BaseTime);
        var scanner = new LibraryScanner(repository, identifier, clock, SystemLocalFileAccess.Instance);
        await scanner.ScanAsync(root, null, CancellationToken.None);

        File.Delete(fileA);
        var result = await scanner.ScanAsync(root, null, CancellationToken.None);

        Assert.False(result.WasOffline);
        Assert.Equal(1, result.Applied.Missing);
        Assert.Single(repository.ListFiles(root.Id), f => f.IsMissing);
    }

    [Fact]
    public async Task Moved_root_relinks_items()
    {
        var dirA = Path.Combine(directory, "RootA");
        var dirB = Path.Combine(directory, "RootB");
        WriteFile(Path.Combine(dirA, "Alpha.2020.mkv"), BaseTime, "1111");
        WriteFile(Path.Combine(dirA, "Beta.2021.mp4"), BaseTime, "222222");

        var rootA = repository.AddRoot(dirA, BaseTime);
        var scanner = new LibraryScanner(repository, identifier, clock, SystemLocalFileAccess.Instance);
        await scanner.ScanAsync(rootA, null, CancellationToken.None);
        var originalIds = repository.ListFiles(rootA.Id)
            .ToDictionary(f => Path.GetFileName(f.Path), f => f.MediaId, StringComparer.OrdinalIgnoreCase);

        Directory.Move(dirA, dirB);
        var rootB = repository.AddRoot(dirB, BaseTime.AddMinutes(10));
        var result = await scanner.ScanAsync(rootB, null, CancellationToken.None);

        Assert.Equal(2, result.Applied.Relinked);
        var relinkedIds = repository.ListFiles(rootB.Id)
            .ToDictionary(f => Path.GetFileName(f.Path), f => f.MediaId, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(originalIds, relinkedIds);
    }

    [Fact]
    public async Task Skips_reparse_points()
    {
        var mediaDir = Path.Combine(directory, "media");
        var targetDir = Path.Combine(directory, "external");
        var junctionDir = Path.Combine(mediaDir, "linked");
        WriteFile(Path.Combine(mediaDir, "Inside.2020.mkv"), BaseTime);
        WriteFile(Path.Combine(targetDir, "Outside.2021.mkv"), BaseTime);

        CreateJunction(junctionDir, targetDir);

        try
        {
            var root = repository.AddRoot(mediaDir, BaseTime);
            var scanner = new LibraryScanner(repository, identifier, clock, SystemLocalFileAccess.Instance);
            var result = await scanner.ScanAsync(root, null, CancellationToken.None);

            Assert.Equal(1, result.Applied.Added);
            var file = Assert.Single(repository.ListFiles(root.Id));
            Assert.EndsWith("Inside.2020.mkv", file.Path, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (Directory.Exists(junctionDir))
                Directory.Delete(junctionDir, recursive: false);
        }
    }

    private static void CreateJunction(string linkPath, string targetPath)
    {
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = "cmd",
            Arguments = $"/c mklink /J \"{linkPath}\" \"{targetPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        })!;
        process.WaitForExit(5000);
        if (process.ExitCode != 0)
            Directory.CreateSymbolicLink(linkPath, targetPath);
    }

    private static void WriteFile(string path, DateTimeOffset lastWriteUtc, string content = "")
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        File.SetLastWriteTimeUtc(path, lastWriteUtc.UtcDateTime);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    private sealed class CountingIdentifier(IMediaIdentifier inner) : IMediaIdentifier
    {
        public int CallCount { get; private set; }
        public int Version => inner.Version;

        public ValueTask<MediaIdentification?> IdentifyAsync(MediaFileInfo file, CancellationToken ct)
        {
            CallCount++;
            return inner.IdentifyAsync(file, ct);
        }
    }

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }
}
