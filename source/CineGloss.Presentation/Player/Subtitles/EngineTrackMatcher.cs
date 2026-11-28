using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;

namespace CineGloss.Presentation.Player.Subtitles;

public static class EngineTrackMatcher
{
    public static string? Find(SubtitleTrack track, IReadOnlyList<MediaTrack> engineTracks)
    {
        foreach (var candidate in engineTracks)
        {
            if (candidate.Kind != MediaTrackKind.Subtitle)
                continue;
            if (track.IsExternal)
            {
                if (candidate.IsExternal &&
                    !string.IsNullOrEmpty(track.ExternalPath) &&
                    string.Equals(candidate.ExternalFileName, track.ExternalPath, StringComparison.OrdinalIgnoreCase))
                    return candidate.Id;
            }
            else if (!candidate.IsExternal &&
                     track.ContainerTrackNumber.HasValue &&
                     candidate.SourceId == track.ContainerTrackNumber)
            {
                return candidate.Id;
            }
        }
        return null;
    }
}
