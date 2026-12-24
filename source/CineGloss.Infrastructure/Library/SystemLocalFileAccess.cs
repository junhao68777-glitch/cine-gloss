using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;

namespace CineGloss.Infrastructure.Library;

public sealed class SystemLocalFileAccess : ILocalFileAccess
{
    public static readonly SystemLocalFileAccess Instance = new();

    private static readonly EnumerationOptions EnumOptions = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System
    };

    public IReadOnlyList<MediaFileInfo>? ListVideos(string rootPath, IProgress<int>? checkedFiles, CancellationToken ct)
    {
        if (LocalFilePath.TryParse(rootPath, out _, out _) || !Directory.Exists(rootPath))
            return null;

        try
        {
            var results = new List<MediaFileInfo>();
            var rootInfo = new DirectoryInfo(rootPath);
            var count = 0;
            foreach (var info in rootInfo.EnumerateFiles("*", EnumOptions))
            {
                ct.ThrowIfCancellationRequested();
                if (++count % 100 == 0)
                    checkedFiles?.Report(count);
                if (!LibraryScanner.IsSupportedVideo(info.Extension))
                    continue;
                results.Add(new MediaFileInfo(info.FullName, info.Length, new DateTimeOffset(info.LastWriteTimeUtc, TimeSpan.Zero)));
            }
            if (count == 0 || count % 100 != 0)
                checkedFiles?.Report(count);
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

    public bool Exists(string path) =>
        !LocalFilePath.TryParse(path, out _, out _) && File.Exists(path);

    public MediaFileInfo? Find(string path)
    {
        if (!Exists(path))
            return null;
        var info = new FileInfo(path);
        return new MediaFileInfo(info.FullName, info.Length, new DateTimeOffset(info.LastWriteTimeUtc, TimeSpan.Zero));
    }

    public Stream OpenRead(string path) =>
        new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 4096, useAsync: true);

    public IReadOnlyList<LocalSiblingFile> ListSubtitles(string videoPath)
    {
        if (LocalFilePath.TryParse(videoPath, out _, out _))
            return [];

        var directory = Path.GetDirectoryName(videoPath);
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
            return [];

        var siblings = new List<LocalSiblingFile>();
        foreach (var fullPath in Directory.EnumerateFiles(directory))
        {
            var ext = Path.GetExtension(fullPath);
            if (!ext.Equals(".srt", StringComparison.OrdinalIgnoreCase) &&
                !ext.Equals(".ass", StringComparison.OrdinalIgnoreCase))
                continue;
            siblings.Add(new LocalSiblingFile(Path.GetFileName(fullPath), Path.GetFullPath(fullPath)));
        }
        return siblings;
    }
}
