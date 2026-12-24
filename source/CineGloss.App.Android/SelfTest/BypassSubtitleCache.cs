#if CINEGLOSS_SELFTEST
using CineGloss.Core.Abstractions;
using CineGloss.Core.Subtitles;

namespace CineGloss.App.Android.SelfTest;

internal sealed class BypassSubtitleCache(ISubtitleTrackCache inner) : ISubtitleTrackCache
{
    public bool Bypass { get; set; }

    public CachedSubtitleTrack? Find(string mediaId, string trackId) =>
        Bypass ? null : inner.Find(mediaId, trackId);

    public void Save(CachedSubtitleTrack track) => inner.Save(track);

    public void Delete(string mediaId, string trackId) => inner.Delete(mediaId, trackId);
}
#endif
