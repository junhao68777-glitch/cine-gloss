namespace CineGloss.Core.Playback;

public static class DefaultAudioTrack
{
    public static string? Choose(IReadOnlyList<MediaTrack> tracks)
    {
        MediaTrack? first = null;
        MediaTrack? markedDefault = null;
        foreach (var track in tracks)
        {
            if (track.Kind != MediaTrackKind.Audio)
                continue;
            if (string.Equals(track.Language, "en", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(track.Language, "eng", StringComparison.OrdinalIgnoreCase))
                return track.Id;

            first ??= track;
            if (track.IsDefault)
                markedDefault ??= track;
        }
        return (markedDefault ?? first)?.Id;
    }
}
