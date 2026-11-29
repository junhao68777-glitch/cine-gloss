namespace CineGloss.Installer.Core;

/// <param name="Root">Drive root such as <c>D:\</c>.</param>
public sealed record DriveState(string Root, bool IsFixed, long TotalBytes, long FreeBytes)
{
    public char Letter => char.ToUpperInvariant(Root[0]);
}

public interface IDiskProbe
{
    string SystemDriveRoot { get; }

    /// <summary>Null when the drive does not exist.</summary>
    DriveState? GetDrive(string root);

    IReadOnlyList<DriveState> GetFixedDrives();
    bool FileExists(string path);
    bool DirectoryExists(string path);
    bool IsNonEmptyDirectory(string path);

    /// <summary>Tries to create and delete a file in an existing directory.</summary>
    bool CanCreateFileIn(string directory);
}

public sealed class SystemDiskProbe : IDiskProbe
{
    public string SystemDriveRoot { get; } = Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\";

    public DriveState? GetDrive(string root)
    {
        try
        {
            var info = new DriveInfo(root);
            if (info.DriveType == DriveType.NoRootDirectory)
                return null;
            if (!info.IsReady)
                return new DriveState(info.Name, false, 0, 0);
            return new DriveState(info.Name, info.DriveType == DriveType.Fixed, info.TotalSize, info.AvailableFreeSpace);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    public IReadOnlyList<DriveState> GetFixedDrives() =>
        DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed)
            .Select(d => GetDrive(d.Name)).OfType<DriveState>().Where(d => d.IsFixed).ToList();

    public bool FileExists(string path) => File.Exists(path);
    public bool DirectoryExists(string path) => Directory.Exists(path);

    public bool IsNonEmptyDirectory(string path)
    {
        try
        {
            return Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Any();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    public bool CanCreateFileIn(string directory)
    {
        try
        {
            var probe = Path.Combine(directory, $".cinegloss-write-test-{Guid.NewGuid():N}");
            using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose))
            {
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
