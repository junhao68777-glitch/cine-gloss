using System.Globalization;
using CineGloss.Core.Library;

namespace CineGloss.Presentation.Library;

/// <summary>A spec tag on the detail page (UX-VIS-19); the key one is drawn solid white.</summary>
public sealed record SpecTag(string Text, bool IsKey);

public static class MediaTechText
{
    /// <summary>
    /// The technical tags plus the certification. The key tag is Dolby Vision, else HDR (HDR10, HLG), else 4K;
    /// with none of them every tag is outlined.
    /// </summary>
    public static IReadOnlyList<SpecTag> SpecTags(MediaTechInfo? tech, string? certification)
    {
        var tags = Tags(tech);
        var key = tech?.DynamicRange switch
        {
            VideoDynamicRange.DolbyVision => "杜比视界",
            VideoDynamicRange.Hdr10 => "HDR10",
            VideoDynamicRange.Hlg => "HLG",
            _ => tags.Contains("4K") ? "4K" : null
        };
        var list = tags.Select(t => new SpecTag(t, t == key)).ToList();
        if (!string.IsNullOrWhiteSpace(certification))
            list.Add(new SpecTag(certification, false));
        return list;
    }

    /// <summary>"文件" cells (UX-BRW-13) from what the probe stores; a missing part reads "未知".</summary>
    public static IReadOnlyList<FactItem> FileCells(MediaTechInfo? tech)
    {
        if (tech is null)
            return [];
        var video = new List<string>(3);
        if (FormatResolution(tech.Width, tech.Height) is { } res)
            video.Add(res);
        if (tech.Width is { } w && tech.Height is { } h)
            video.Add(FormattableString.Invariant($"{w}×{h}"));
        video.Add(tech.DynamicRange switch
        {
            VideoDynamicRange.Hdr10 => "HDR10",
            VideoDynamicRange.Hlg => "HLG",
            VideoDynamicRange.DolbyVision => "杜比视界",
            _ => "SDR"
        });
        var subtitles = tech.EnglishSubtitleTracks > 0
            ? string.Create(CultureInfo.InvariantCulture, $"英文字幕 {tech.EnglishSubtitleTracks} 条")
            : "没有英文字幕";
        return
        [
            new FactItem("视频", string.Join(" · ", video)),
            new FactItem("音频", FormatAudio(tech.AudioCodec, tech.AudioChannels) ?? "未知"),
            new FactItem("字幕", subtitles)
        ];
    }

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

    public static string OriginalServerFile(MediaTechInfo? tech)
    {
        var parts = new List<string> { "原始文件", "不转码" };
        if (tech is not null)
        {
            var resolution = tech.Height is > 0 ? $"{tech.Height}p" : FormatResolution(tech.Width, tech.Height);
            var hdr = tech.DynamicRange switch
            {
                VideoDynamicRange.Hdr10 => "HDR10",
                VideoDynamicRange.Hlg => "HLG",
                VideoDynamicRange.DolbyVision => "杜比视界",
                _ => null
            };
            var video = string.Join(" ", new[] { resolution, hdr }.OfType<string>());
            if (video.Length > 0)
                parts.Add(video);
            if (FormatAudio(tech.AudioCodec, tech.AudioChannels) is { } audio)
                parts.Add(audio);
        }
        return string.Join(" · ", parts);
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
