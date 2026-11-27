using CineGloss.Core.Playback;

namespace CineGloss.Presentation.Text;

public static class AudioTrackLabel
{
    public static string Format(MediaTrack track)
    {
        var title = !string.IsNullOrWhiteSpace(track.Title) ? track.Title
            : !string.IsNullOrWhiteSpace(track.Language) ? track.Language : $"音轨 {track.Id}";
        var channels = track.ChannelCount switch
        {
            1 => "1.0", 2 => "2.0", 6 => "5.1", 8 => "7.1",
            > 0 => $"{track.ChannelCount} 声道", _ => null,
        };
        var detail = string.Join(' ', new[] { FormatCodec(track.Codec, track.CodecProfile), channels }
            .Where(value => !string.IsNullOrEmpty(value)));
        return detail.Length == 0 ? title : $"{title} · {detail}";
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
