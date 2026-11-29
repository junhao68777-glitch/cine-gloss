using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;

namespace CineGloss.Infrastructure.Library;

public sealed record ScanResult(long RootId, bool WasOffline, ScanApplyResult Applied);

public sealed class LibraryScanner(ILibraryRepository repository, IMediaIdentifier identifier, IClock clock)
{
    private static readonly EnumerationOptions EnumOptions = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System
    };

    public async Task<ScanResult> ScanAsync(LibraryRoot root, CancellationToken ct)
    {
        var files = await Task.Run(() => TryEnumerate(root.Path, ct), ct);
        if (files is null)
            return new ScanResult(root.Id, true, new ScanApplyResult(0, 0, 0, 0));

        var indexed = repository.ListFiles(root.Id)
            .ToDictionary(item => item.Path, StringComparer.OrdinalIgnoreCase);

        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var changed = new List<ScannedFile>();

        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();
            seenPaths.Add(file.Path);

            if (indexed.TryGetValue(file.Path, out var existing) &&
                !existing.IsMissing &&
                existing.Size == file.Size &&
                existing.LastWriteTimeUtc.ToUnixTimeMilliseconds() == file.LastWriteTimeUtc.ToUnixTimeMilliseconds() &&
                existing.IdentifyVersion >= identifier.Version)
            {
                continue;
            }

            var identification = await identifier.IdentifyAsync(file, ct);
            changed.Add(new ScannedFile(file, identification, identifier.Version));
        }

        var missingIds = indexed.Values
            .Where(item => !item.IsMissing && !seenPaths.Contains(item.Path))
            .Select(item => item.MediaId)
            .ToArray();

        var applied = repository.ApplyScan(root.Id, new ScanChanges(changed, missingIds), File.Exists, clock.UtcNow);
        return new ScanResult(root.Id, false, applied);
    }

    private static List<MediaFileInfo>? TryEnumerate(string rootPath, CancellationToken ct)
    {
        if (!Directory.Exists(rootPath))
            return null;

        try
        {
            var results = new List<MediaFileInfo>();
            var rootInfo = new DirectoryInfo(rootPath);
            foreach (var info in rootInfo.EnumerateFiles("*", EnumOptions))
            {
                ct.ThrowIfCancellationRequested();
                if (!IsSupportedVideo(info.Extension))
                    continue;
                results.Add(new MediaFileInfo(info.FullName, info.Length, new DateTimeOffset(info.LastWriteTimeUtc, TimeSpan.Zero)));
            }
            return results;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    internal static bool IsSupportedVideo(string extension) =>
        string.Equals(extension, ".mkv", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(extension, ".mp4", StringComparison.OrdinalIgnoreCase);
}
