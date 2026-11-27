using CineGloss.Core.Playback;

namespace CineGloss.Presentation.Text;

public static class AudioOutputText
{
    public static string? Format(AudioOutputInfo? output)
    {
        if (output is null)
            return null;

        if (output.IsPassthrough)
        {
            var formatCodec = output.Format!["spdif-".Length..];
            var codec = formatCodec == "dts-hd" ? "DTS-HD" : AudioTrackLabel.FormatCodec(output.CodecName ?? formatCodec);
            return $"直通：{codec}";
        }

        var layout = output.Channels?.Split('(', 2)[0];
        var channels = layout switch
        {
            "stereo" => "2.0",
            "mono" => "1.0",
            null or "" => FormattableString.Invariant($"{output.ChannelCount} 声道"),
            _ => layout,
        };
        return $"PCM {channels}";
    }
}
