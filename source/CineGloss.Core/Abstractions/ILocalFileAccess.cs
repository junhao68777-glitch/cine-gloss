using CineGloss.Core.Library;

namespace CineGloss.Core.Abstractions;

public sealed record LocalSiblingFile(string Name, string Path);

public interface ILocalFileAccess
{
    IReadOnlyList<MediaFileInfo>? ListVideos(string rootPath, IProgress<int>? checkedFiles, CancellationToken ct);
    bool Exists(string path);
    MediaFileInfo? Find(string path);
    Stream OpenRead(string path);
    IReadOnlyList<LocalSiblingFile> ListSubtitles(string videoPath);
}
