using CineGloss.Core.Abstractions;

namespace CineGloss.Presentation.Tests.Fakes;

internal sealed class MemorySubtitleCache : ISubtitleTrackCache
{
    private readonly Dictionary<(string, string), CachedSubtitleTrack> _items = [];
    public CachedSubtitleTrack? Find(string mediaId, string trackId) => _items.GetValueOrDefault((mediaId, trackId));
    public void Save(CachedSubtitleTrack track) => _items[(track.MediaId, track.TrackId)] = track;
    public void Delete(string mediaId, string trackId) => _items.Remove((mediaId, trackId));
}
