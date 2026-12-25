using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;

namespace CineGloss.Presentation.Tests.Fakes;

internal sealed class MemoryHistory : IMediaItemRepository, IWatchHistoryRepository
{
    private readonly Dictionary<string, MediaItem> media = [];
    private readonly Dictionary<string, WatchRecord> history = [];
    public int SaveCount { get; private set; }
    public MediaItem GetOrAdd(VideoIdentity identity)
    {
        if (!media.TryGetValue(identity.Path, out var item))
            media.Add(identity.Path, item = new(identity.Path, identity.Path, identity.Size, identity.LastWriteTimeUtc, Path.GetFileNameWithoutExtension(identity.Path)));
        return item;
    }
    MediaItem? IMediaItemRepository.Find(string id) => media.GetValueOrDefault(id);
    public MediaItem? FindByPath(string path) => media.Values.FirstOrDefault(m => string.Equals(m.Path, path, StringComparison.OrdinalIgnoreCase));
    public IReadOnlyList<MediaItem> ListLocal(string fileName, long size) => [];
    public void MoveTo(string mediaId, string path) { }
    public WatchRecord? Find(string id) => history.GetValueOrDefault(id);
    public void Save(WatchRecord record) { history[record.MediaId] = record; SaveCount++; }
    public IReadOnlyList<WatchHistoryEntry> List() => history.Values.OrderByDescending(r => r.LastWatchedUtc).Select(r => new WatchHistoryEntry(media[r.MediaId], r)).ToArray();
    public void Delete(string mediaId, DateTimeOffset deletedUtc) => history.Remove(mediaId);
    public void Clear(DateTimeOffset deletedUtc) => history.Clear();
}

internal sealed class MemorySettings : ISettingsStore
{
    public AppSettings Current { get; private set; } = new();
    public event EventHandler? Changed;
    public void Update(Func<AppSettings, AppSettings> change) { Current = change(Current); Changed?.Invoke(this, EventArgs.Empty); }
}

internal sealed class FixedClock : IClock
{
    public DateTimeOffset UtcNow { get; } = new(2026, 11, 27, 18, 34, 0, TimeSpan.Zero);
}

internal sealed class TestMediaAvailability(Func<string, bool> fileExists) : IMediaAvailability
{
    public MediaAvailability Check(string path) => fileExists(path)
        ? MediaAvailability.Available : new(AvailabilityKind.MissingFile);
}

internal sealed class TestSources(bool exists = true) : IVideoSourceFactory
{
    public IVideoSource? TryCreate(string path) => exists ? new TestSource(path) : null;

    private sealed class TestSource(string path) : IVideoSource
    {
        public string PlaybackUri => path;
        public VideoIdentity Identity => new(path, 1, DateTimeOffset.UnixEpoch);
        public ValueTask<Stream> OpenReadAsync(CancellationToken ct) => ValueTask.FromResult<Stream>(Stream.Null);
    }
}
