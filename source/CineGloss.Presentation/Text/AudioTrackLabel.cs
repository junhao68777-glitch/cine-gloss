using CineGloss.Core.Playback;

namespace CineGloss.Presentation.Text;

public static class AudioTrackLabel
{
    public static string Name(MediaTrack track, int? ordinal = null)
    {
        if (!string.IsNullOrWhiteSpace(track.Title))
            return track.Title;
        if (!string.IsNullOrWhiteSpace(track.Language) &&
            !string.Equals(track.Language.Trim(), "und", StringComparison.OrdinalIgnoreCase))
            return track.Language;
        return ordinal is { } number ? $"音轨 {number}" : $"音轨 {track.Id}";
    }

    public static string Detail(MediaTrack track)
    {
        var channels = track.ChannelCount switch
        {
            1 => "1.0", 2 => "2.0", 6 => "5.1", 8 => "7.1",
            > 0 => $"{track.ChannelCount} 声道", _ => null,
        };
        return string.Join(' ', new[] { FormatCodec(track.Codec, track.CodecProfile), channels }
            .Where(value => !string.IsNullOrEmpty(value)));
    }

    public static string Format(MediaTrack track, int? ordinal = null)
    {
        var name = Name(track, ordinal);
        var detail = Detail(track);
        return detail.Length == 0 ? name : $"{name} · {detail}";
    }

    internal static string? FormatCodec(string? codec, string? profile = null) => codec?.ToLowerInvariant() switch
    {
        "ac3" => "AC3", "eac3" => "E-AC3", "truehd" => "TrueHD",
        "dts" => profile?.StartsWith("DTS", StringComparison.OrdinalIgnoreCase) == true ? profile : "DTS",
        "flac" => "FLAC", "opus" => "Opus",
        { } name when name.StartsWith("pcm_", StringComparison.Ordinal) => "PCM",
        _ => codec?.ToUpperInvariant(),
    };
}
