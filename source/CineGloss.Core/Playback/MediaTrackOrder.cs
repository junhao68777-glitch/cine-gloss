using System.Globalization;

namespace CineGloss.Core.Playback;

public static class MediaTrackOrder
{
    public static int? ParseSourceId(string? formatId)
    {
        if (string.IsNullOrEmpty(formatId))
            return null;

        var separator = formatId.LastIndexOfAny([':', '/']);
        var tail = separator >= 0 ? formatId.AsSpan(separator + 1) : formatId.AsSpan();
        return tail.Length > 0 && int.TryParse(tail, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            ? id
            : null;
    }

    public static IReadOnlyList<MediaTrack> AudioInFileOrder(IReadOnlyList<MediaTrack> tracks)
    {
        if (tracks.Count < 2)
            return tracks;

        var audioIndices = new List<int>();
        var audioTracks = new List<MediaTrack>();
        for (var index = 0; index < tracks.Count; index++)
        {
            var track = tracks[index];
            if (track.Kind != MediaTrackKind.Audio)
                continue;
            if (track.SourceId is null)
                return tracks;

            audioIndices.Add(index);
            audioTracks.Add(track);
        }

        if (audioTracks.Count < 2)
            return tracks;

        var sorted = audioTracks
            .Select((track, originalIndex) => (track, originalIndex))
            .OrderBy(item => item.track.SourceId!.Value)
            .ThenBy(item => item.originalIndex)
            .Select(item => item.track)
            .ToList();

        var result = tracks.ToArray();
        for (var i = 0; i < audioIndices.Count; i++)
            result[audioIndices[i]] = sorted[i];
        return result;
    }
}
