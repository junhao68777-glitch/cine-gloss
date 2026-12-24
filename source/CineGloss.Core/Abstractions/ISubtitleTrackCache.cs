using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Abstractions;

public sealed record CachedSubtitleTrack(
    string MediaId,
    string TrackId,
    string ExtractorVersion,
    long SourceSize,
    DateTimeOffset SourceLastWriteUtc,
    string SourceHash,
    IReadOnlyList<Cue> Cues);

public interface ISubtitleTrackCache
{
    CachedSubtitleTrack? Find(string mediaId, string trackId);
    void Save(CachedSubtitleTrack track);
    void Delete(string mediaId, string trackId);
}
