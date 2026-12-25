using CineGloss.Core.Library;
using CineGloss.Core.Playback;

namespace CineGloss.Core.Abstractions;

public sealed record WatchHistoryEntry(MediaItem Item, WatchRecord Record)
{
    public bool FromOtherDevice { get; init; }
}

public interface IWatchHistoryRepository
{
    void Save(WatchRecord record);
    WatchRecord? Find(string mediaId);
    IReadOnlyList<WatchHistoryEntry> List();
    /// <summary>Removes the record and its pending progress; server items remember <paramref name="deletedUtc"/>.</summary>
    void Delete(string mediaId, DateTimeOffset deletedUtc);
    void Clear(DateTimeOffset deletedUtc);
}
