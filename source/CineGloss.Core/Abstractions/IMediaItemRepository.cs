using CineGloss.Core.Library;
using CineGloss.Core.Playback;

namespace CineGloss.Core.Abstractions;

public interface IMediaItemRepository
{
    MediaItem GetOrAdd(VideoIdentity identity);
    MediaItem? Find(string id);
    MediaItem? FindByPath(string path);
    IReadOnlyList<MediaItem> ListLocal(string fileName, long size);
    void MoveTo(string mediaId, string path);
}
