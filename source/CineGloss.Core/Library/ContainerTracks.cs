using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Library;

public enum ContainerTrackKind { Video, Audio, Text, Other }

public sealed record ContainerTrack(
    ContainerTrackKind Kind,
    string? MimeType,
    int? Width,
    int? Height,
    int? ColorTransfer,
    int? Channels,
    string? Language);

public static class ContainerTracks
{
    public static MediaTechInfo? ToTechInfo(IReadOnlyList<ContainerTrack> tracks, TimeSpan? duration)
    {
        ArgumentNullException.ThrowIfNull(tracks);

        ContainerTrack? firstVideo = null;
        var hasDolbyVision = false;
        ContainerTrack? firstAudio = null;
        var englishSubtitles = 0;

        foreach (var track in tracks)
        {
            switch (track.Kind)
            {
                case ContainerTrackKind.Video:
                    firstVideo ??= track;
                    if (string.Equals(NormalizeMime(track.MimeType), "video/dolby-vision", StringComparison.Ordinal))
                        hasDolbyVision = true;
                    break;
                case ContainerTrackKind.Audio:
                    firstAudio ??= track;
                    break;
                case ContainerTrackKind.Text:
                    if (SubtitleLanguage.IsEnglish(track.Language))
                        englishSubtitles++;
                    break;
            }
        }

        if (firstVideo is null)
            return null;

        var dynamicRange = ResolveDynamicRange(hasDolbyVision, firstVideo.ColorTransfer);
        var audioCodec = firstAudio is null ? null : NormalizeAudioCodec(firstAudio.MimeType);
        var audioChannels = firstAudio?.Channels;

        return new MediaTechInfo(
            firstVideo.Width,
            firstVideo.Height,
            dynamicRange,
            audioCodec,
            audioChannels,
            englishSubtitles,
            duration);
    }

    private static VideoDynamicRange ResolveDynamicRange(bool hasDolbyVision, int? colorTransfer)
    {
        if (hasDolbyVision)
            return VideoDynamicRange.DolbyVision;
        return colorTransfer switch
        {
            6 => VideoDynamicRange.Hdr10,
            7 => VideoDynamicRange.Hlg,
            _ => VideoDynamicRange.Sdr
        };
    }

    private static string? NormalizeAudioCodec(string? mimeType)
    {
        var mime = NormalizeMime(mimeType);
        if (string.IsNullOrEmpty(mime))
            return null;

        return mime switch
        {
            "audio/ac3" => "ac3",
            "audio/eac3" or "audio/eac3-joc" => "eac3",
            "audio/true-hd" => "truehd",
            "audio/vnd.dts" or "audio/vnd.dts.hd" => "dts",
            "audio/mp4a-latm" => "aac",
            "audio/mpeg" => "mp3",
            "audio/raw" => "pcm",
            _ => FallbackAudioCodec(mime)
        };
    }

    private static string? FallbackAudioCodec(string mime)
    {
        var slash = mime.IndexOf('/');
        var sub = slash >= 0 ? mime[(slash + 1)..] : mime;
        if (sub.StartsWith("x-", StringComparison.Ordinal))
            sub = sub[2..];
        if (sub.StartsWith("vnd.", StringComparison.Ordinal))
            sub = sub[4..];
        return sub.Length == 0 ? null : sub;
    }

    private static string NormalizeMime(string? mimeType)
    {
        if (string.IsNullOrWhiteSpace(mimeType))
            return string.Empty;
        var semi = mimeType.IndexOf(';');
        var core = semi >= 0 ? mimeType[..semi] : mimeType;
        return core.Trim().ToLowerInvariant();
    }
}
