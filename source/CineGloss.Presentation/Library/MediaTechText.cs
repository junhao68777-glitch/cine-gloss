using System.Globalization;
using CineGloss.Core.Library;

namespace CineGloss.Presentation.Library;

public static class MediaTechText
{
    public static IReadOnlyList<string> Tags(MediaTechInfo? tech)
    {
        if (tech is null)
            return [];

        var tags = new List<string>(4);
        if (FormatResolution(tech.Width, tech.Height) is { } res)
            tags.Add(res);

        var dr = tech.DynamicRange switch
        {
            VideoDynamicRange.Hdr10 => "HDR10",
            VideoDynamicRange.Hlg => "HLG",
            VideoDynamicRange.DolbyVision => "杜比视界",
            _ => null
        };
        if (dr is not null)
            tags.Add(dr);

        if (FormatAudio(tech.AudioCodec, tech.AudioChannels) is { } audio)
            tags.Add(audio);

        if (tech.EnglishSubtitleTracks > 0)
            tags.Add(string.Create(CultureInfo.InvariantCulture, $"英文字幕 {tech.EnglishSubtitleTracks} 条"));

        return tags;
    }

    private static string? FormatResolution(int? width, int? height)
    {
        if (height is null && width is null)
            return null;
        if (height >= 2000 || width >= 3800)
            return "4K";
        if (height >= 1000)
            return "1080p";
        if (height >= 700)
            return "720p";
        return height is > 0 ? string.Create(CultureInfo.InvariantCulture, $"{height.Value}p") : null;
    }

    private static string? FormatAudio(string? codec, int? channels)
    {
        if (string.IsNullOrWhiteSpace(codec))
            return null;

        var name = codec.Trim().ToLowerInvariant() switch
        {
            "ac3" => "AC-3",
            "eac3" => "E-AC-3",
            "truehd" => "TrueHD",
            "dts" => "DTS",
            "aac" => "AAC",
            "flac" => "FLAC",
            "opus" => "Opus",
            var other => other.ToUpperInvariant()
        };

        if (channels is null or <= 0)
            return name;

        var layout = channels.Value switch
        {
            2 => "2.0",
            6 => "5.1",
            8 => "7.1",
            var n => string.Create(CultureInfo.InvariantCulture, $"{n} 声道")
        };
        return $"{name} {layout}";
    }
}
