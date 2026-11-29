using System.Buffers.Binary;
using System.Text;
using CineGloss.Installer.Core;

namespace CineGloss.Installer.Tests;

internal static class PayloadFile
{
    /// <summary>Writes fake installer bytes + setup + manifest + trailer, like Build-Package.ps1 does.</summary>
    public static string Write(string folder, byte[] setup, string manifestJson)
    {
        var path = Path.Combine(folder, "CineGloss.App-win-Setup.exe");
        var manifest = Encoding.UTF8.GetBytes(manifestJson);
        using var stream = File.Create(path);
        stream.Write("MZ fake installer"u8);
        stream.Write(setup);
        stream.Write(manifest);
        var trailer = new byte[SetupPayload.TrailerLength];
        "CGSETUP1"u8.CopyTo(trailer);
        BinaryPrimitives.WriteInt64LittleEndian(trailer.AsSpan(8), setup.Length);
        BinaryPrimitives.WriteInt64LittleEndian(trailer.AsSpan(16), manifest.Length);
        stream.Write(trailer);
        return path;
    }

    public static SetupPayload Create(string folder) =>
        SetupPayload.Read(Write(folder, "setup-bytes"u8.ToArray(), """{"schemaVersion":1,"version":"1.1.0","installedBytes":100}"""))!;
}

internal sealed class FakeDisk : IDiskProbe
{
    public const long Gb = 1024L * 1024 * 1024;

    public Dictionary<char, DriveState> Drives { get; } = new()
    {
        ['C'] = new(@"C:\", true, 200 * Gb, 30 * Gb),
        ['D'] = new(@"D:\", true, 900 * Gb, 800 * Gb),
    };

    public HashSet<string> Directories { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> NonEmpty { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> Files { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> ReadOnly { get; } = new(StringComparer.OrdinalIgnoreCase);

    public string SystemDriveRoot => @"C:\";
    public DriveState? GetDrive(string root) => Drives.GetValueOrDefault(char.ToUpperInvariant(root[0]));
    public IReadOnlyList<DriveState> GetFixedDrives() => Drives.Values.Where(d => d.IsFixed).ToList();
    public bool FileExists(string path) => Files.Contains(path);
    public bool DirectoryExists(string path) => path.Length == 3 || Directories.Contains(path) || NonEmpty.Contains(path);
    public bool IsNonEmptyDirectory(string path) => path.Length == 3 || NonEmpty.Contains(path);
    public bool CanCreateFileIn(string directory) => !ReadOnly.Contains(directory);
}

internal sealed class RecordingProgress : IInstallProgress
{
    public List<(InstallStep Step, StepState State)> Events { get; } = [];
    public List<(long Copied, long Total)> Copies { get; } = [];
    public void Step(InstallStep step, StepState state) => Events.Add((step, state));
    public void Copy(long copied, long total) => Copies.Add((copied, total));
}

/// <summary>Mimics Velopack: a non-empty target is replaced (old contents deleted), then app files are written.</summary>
internal sealed class FakeSetupRunner(int exitCode = 0) : ISetupRunner
{
    public List<string> Roots { get; } = [];

    public Task<int> RunAsync(string setupExe, string installRoot, string logFile, CancellationToken ct)
    {
        Assert.True(File.Exists(setupExe));
        Assert.Equal("setup-bytes", File.ReadAllText(setupExe));
        Roots.Add(installRoot);
        if (exitCode != 0)
            return Task.FromResult(exitCode);
        if (Directory.Exists(installRoot))
            Directory.Delete(installRoot, recursive: true);
        Directory.CreateDirectory(Path.Combine(installRoot, "current"));
        File.WriteAllText(Path.Combine(installRoot, "Update.exe"), "");
        File.WriteAllText(Path.Combine(installRoot, "current", "CineGloss.exe"), "");
        return Task.FromResult(0);
    }
}

internal sealed class FakeShortcut(bool fail = false) : IDesktopShortcut
{
    public List<string> Targets { get; } = [];

    public void Create(string targetExe)
    {
        if (fail)
            throw new IOException("no desktop");
        Targets.Add(targetExe);
    }
}
