using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;

namespace CineGloss.Infrastructure.Library;

public sealed record ScanResult(long RootId, bool WasOffline, ScanApplyResult Applied);

public sealed class LibraryScanner(ILibraryRepository repository, IMediaIdentifier identifier, IClock clock, ILocalFileAccess files)
{
    public async Task<ScanResult> ScanAsync(LibraryRoot root, IProgress<int>? checkedFiles, CancellationToken ct)
    {
        var found = await Task.Run(() => files.ListVideos(root.Path, checkedFiles, ct), ct);
        if (found is null)
            return new ScanResult(root.Id, true, new ScanApplyResult(0, 0, 0, 0));

        var indexed = repository.ListFiles(root.Id)
            .ToDictionary(item => item.Path, StringComparer.OrdinalIgnoreCase);

        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var changed = new List<ScannedFile>();

        foreach (var file in found)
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

        var applied = repository.ApplyScan(root.Id, new ScanChanges(changed, missingIds), files.Exists, clock.UtcNow);
        return new ScanResult(root.Id, false, applied);
    }

    public static bool IsSupportedVideo(string extension) =>
        string.Equals(extension, ".mkv", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(extension, ".mp4", StringComparison.OrdinalIgnoreCase);
}
