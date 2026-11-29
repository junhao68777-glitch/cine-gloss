using System.Text.RegularExpressions;

namespace CineGloss.Installer.Core;

public enum LocationStatus
{
    Ok,
    Info,
    Warning,
    Error,
}

/// <param name="Path">Normalized path, with <c>\CineGloss</c> appended when a rule asked for it.</param>
/// <param name="Drive">Null when the path has no usable drive.</param>
public sealed record LocationCheck(string Path, LocationStatus Status, string Message, DriveState? Drive, long RequiredBytes)
{
    public bool CanInstall => Status != LocationStatus.Error;
}

/// <summary>Default location and the ordered location checks of product-design-installer.md section 5.</summary>
public sealed partial class InstallLocationRules(
    IDiskProbe disk,
    string legacyDataDir,
    string fallbackLocation,
    ExistingInstall? existing,
    long baseRequiredBytes,
    long legacyDataBytes)
{
    public const string AppFolderName = "CineGloss";
    public const int MaxPathLength = 150;
    public const long VelopackHeadroomBytes = 50L * 1024 * 1024;

    public string GetDefaultLocation()
    {
        if (existing is not null)
            return existing.Location;
        var best = disk.GetFixedDrives()
            .Where(d => !SameDrive(d.Root, disk.SystemDriveRoot))
            .Where(d => d.FreeBytes >= RequiredBytes(d.Root, moveLegacyData: true))
            .OrderByDescending(d => d.FreeBytes)
            .FirstOrDefault();
        return best is null ? fallbackLocation : best.Root.ToUpperInvariant() + AppFolderName;
    }

    public long RequiredBytes(string path, bool moveLegacyData) =>
        baseRequiredBytes + (moveLegacyData && legacyDataBytes > 0 && !SameDrive(path, legacyDataDir) ? legacyDataBytes : 0);

    public LocationCheck Check(string input, bool moveLegacyData)
    {
        var path = Normalize(input);
        if (!FullPathPattern().IsMatch(path))
            return Error(path, InstallerText.NeedFullPath);
        path = char.ToUpperInvariant(path[0]) + path[1..];
        if (path.IndexOfAny(['<', '>', '"', '|', '?', '*']) >= 0 || path.IndexOf(':', 2) >= 0 || path.Any(char.IsControl))
            return Error(path, InstallerText.InvalidCharacters);

        var drive = disk.GetDrive(path[..3]);
        if (drive is null)
            return Error(path, InstallerText.DriveMissing(path[0]));
        if (!drive.IsFixed)
            return Error(path, InstallerText.NotLocalDisk);
        if (IsSameOrInside(path, legacyDataDir))
            return Error(path, InstallerText.InsideLegacyData, drive);

        string? info = null;
        if (path.Length == 3)
        {
            path += AppFolderName;
            info = InstallerText.DriveRootAppended;
        }
        if (!IsExistingInstall(path) && IsOccupied(path))
        {
            var original = path;
            path = Path.Combine(path, AppFolderName);
            if (IsOccupied(path))
                return Error(path, InstallerText.FolderOccupied, drive);
            info = InstallerText.NonEmptyAppended(original);
        }
        if (path.Length > MaxPathLength)
            return Error(path, InstallerText.PathTooLong, drive);
        if (!disk.CanCreateFileIn(NearestExistingDirectory(path)))
            return Error(path, InstallerText.NeedsAdmin, drive);

        var required = RequiredBytes(path, moveLegacyData);
        if (drive.FreeBytes < required)
            return new LocationCheck(path, LocationStatus.Error, InstallerText.NotEnoughSpace(required, drive.FreeBytes), drive, required);
        if (info is not null)
            return new LocationCheck(path, LocationStatus.Info, info, drive, required);
        if (existing is null && SameDrive(path, disk.SystemDriveRoot))
            return new LocationCheck(path, LocationStatus.Warning, InstallerText.SystemDriveWarning(drive.Letter), drive, required);
        return new LocationCheck(path, LocationStatus.Ok, "", drive, required);

        LocationCheck Error(string p, string message, DriveState? d = null) =>
            new(p, LocationStatus.Error, message, d, d is null ? 0 : RequiredBytes(p, moveLegacyData));
    }

    /// <summary>Trims spaces, turns <c>/</c> into <c>\</c> and drops trailing separators (a drive root keeps its <c>\</c>).</summary>
    public static string Normalize(string input)
    {
        var path = input.Trim().Replace('/', '\\');
        while (path.Length > 3 && path.EndsWith('\\'))
            path = path[..^1];
        if (path.Length == 2 && path[1] == ':')
            path += '\\';
        return path;
    }

    public static bool SamePath(string a, string b) =>
        string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>The path itself or its closest existing parent folder.</summary>
    public string NearestExistingDirectory(string path)
    {
        for (var current = path; !string.IsNullOrEmpty(current); current = Path.GetDirectoryName(current))
        {
            if (disk.DirectoryExists(current))
                return current;
        }
        return path.Length >= 3 ? path[..3] : path;
    }

    private bool IsExistingInstall(string path) => existing is not null && SamePath(path, existing.Location);

    private bool IsOccupied(string path) => disk.FileExists(path) || disk.IsNonEmptyDirectory(path);

    private static bool SameDrive(string a, string b) =>
        a.Length >= 2 && b.Length >= 2 && char.ToUpperInvariant(a[0]) == char.ToUpperInvariant(b[0]) && a[1] == ':' && b[1] == ':';

    private static bool IsSameOrInside(string path, string folder)
    {
        var f = Normalize(folder).TrimEnd('\\');
        return path.Equals(f, StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith(f + "\\", StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(@"^[A-Za-z]:\\")]
    private static partial Regex FullPathPattern();
}
