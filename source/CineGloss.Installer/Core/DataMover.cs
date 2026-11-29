namespace CineGloss.Installer.Core;

/// <summary>
/// Moves a data folder. Same volume: one rename. Other volume: copy to <c>{destination}.partial</c>, rename it to
/// <c>destination</c>, then delete the source; when the copy fails the partial copy is removed and the source is untouched.
/// </summary>
public sealed class DataMover(Func<string, string, bool>? isSameVolume = null)
{
    private const int BufferSize = 1 << 20;
    private readonly Func<string, string, bool> sameVolume = isSameVolume ?? DefaultSameVolume;

    public bool IsSameVolume(string a, string b) => sameVolume(a, b);

    /// <returns>False when the data was moved but the source could not be fully deleted.</returns>
    public async Task<bool> MoveAsync(string source, string destination, Action<long, long>? progress, CancellationToken ct)
    {
        if (Directory.Exists(destination) || File.Exists(destination))
            throw new IOException($"Destination already exists: {destination}");
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        if (sameVolume(source, destination))
        {
            Directory.Move(source, destination);
            return true;
        }

        var partial = destination + ".partial";
        try
        {
            if (Directory.Exists(partial))
                Directory.Delete(partial, recursive: true);
            await CopyTreeAsync(source, partial, progress, ct);
            Directory.Move(partial, destination);
        }
        catch
        {
            TryDelete(partial);
            throw;
        }

        try
        {
            Directory.Delete(source, recursive: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static async Task CopyTreeAsync(string source, string target, Action<long, long>? progress, CancellationToken ct)
    {
        var root = new DirectoryInfo(source);
        var files = root.EnumerateFiles("*", SearchOption.AllDirectories).ToList();
        var total = files.Sum(f => f.Length);
        long copied = 0;
        progress?.Invoke(0, total);

        Directory.CreateDirectory(target);
        foreach (var dir in root.EnumerateDirectories("*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, dir.FullName)));

        var buffer = new byte[BufferSize];
        foreach (var file in files)
        {
            var destination = Path.Combine(target, Path.GetRelativePath(source, file.FullName));
            await using (var input = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan))
            await using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, FileOptions.Asynchronous))
            {
                int read;
                while ((read = await input.ReadAsync(buffer, ct)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read), ct);
                    copied += read;
                    progress?.Invoke(copied, total);
                }
            }
            File.SetLastWriteTimeUtc(destination, file.LastWriteTimeUtc);
        }
    }

    private static void TryDelete(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Leaves a .partial folder next to the install root; the next attempt deletes it first.
        }
    }

    private static bool DefaultSameVolume(string a, string b) =>
        string.Equals(Path.GetPathRoot(Path.GetFullPath(a)), Path.GetPathRoot(Path.GetFullPath(b)), StringComparison.OrdinalIgnoreCase);
}
