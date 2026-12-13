using CineGloss.Core.Library;
using CineGloss.Core.Subtitles;

namespace CineGloss.Core.MediaServers;

public static class ServerTechMapper
{
    private static readonly HashSet<string> ImageCodecs = new(StringComparer.OrdinalIgnoreCase)
    {
        "pgssub", "dvdsub", "dvbsub", "dvd_subtitle", "hdmv_pgs_subtitle"
    };

    public static MediaTechInfo ToTech(ServerMediaSource source, long? runTimeTicks)
    {
        var video = source.Streams.FirstOrDefault(stream => stream.Type.Equals("Video", StringComparison.OrdinalIgnoreCase));
        var audio = source.Streams.FirstOrDefault(stream => stream.Type.Equals("Audio", StringComparison.OrdinalIgnoreCase));
        var englishText = source.Streams.Count(stream =>
            stream.Type.Equals("Subtitle", StringComparison.OrdinalIgnoreCase)
            && SubtitleLanguage.IsEnglish(stream.Language)
            && (stream.Codec is null || !ImageCodecs.Contains(stream.Codec)));
        return new MediaTechInfo(video?.Width, video?.Height,
            ToRange(video?.VideoRange, video?.VideoRangeType), audio?.Codec, audio?.Channels,
            englishText, runTimeTicks is { } ticks ? TimeSpan.FromTicks(ticks) : null);
    }

    public static VideoDynamicRange ToRange(string? videoRange, string? videoRangeType)
    {
        var value = $"{videoRange} {videoRangeType}".Replace(" ", "", StringComparison.Ordinal).ToLowerInvariant();
        if (value.Contains("dovi", StringComparison.Ordinal) || value.Contains("dolbyvision", StringComparison.Ordinal))
            return VideoDynamicRange.DolbyVision;
        if (value.Contains("hlg", StringComparison.Ordinal))
            return VideoDynamicRange.Hlg;
        if (value.Contains("hdr", StringComparison.Ordinal))
            return VideoDynamicRange.Hdr10;
        return VideoDynamicRange.Sdr;
    }
}
