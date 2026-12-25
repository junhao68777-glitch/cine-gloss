using CineGloss.Core.Library;
using Xunit;

namespace CineGloss.Core.Tests.Library;

public sealed class ContainerTracksTests
{
    [Fact]
    public void Converts_dolby_vision_audio_codec_and_english_subtitles()
    {
        var tech = ContainerTracks.ToTechInfo([
            new(ContainerTrackKind.Video, "video/dolby-vision", 3840, 2160, 6, null, null),
            new(ContainerTrackKind.Audio, "audio/eac3-joc", null, null, null, 6, "zh"),
            new(ContainerTrackKind.Audio, "audio/true-hd", null, null, null, 8, "en"),
            new(ContainerTrackKind.Text, "application/x-media3-cues", null, null, null, null, "en")
        ], TimeSpan.FromMinutes(50));

        Assert.Equal(
            new MediaTechInfo(3840, 2160, VideoDynamicRange.DolbyVision, "eac3", 6, 1, TimeSpan.FromMinutes(50)),
            tech);
    }

    [Theory]
    [InlineData(6, VideoDynamicRange.Hdr10)]
    [InlineData(7, VideoDynamicRange.Hlg)]
    [InlineData(3, VideoDynamicRange.Sdr)]
    [InlineData(null, VideoDynamicRange.Sdr)]
    public void Maps_color_transfer_to_dynamic_range(int? colorTransfer, VideoDynamicRange expected)
    {
        var tech = ContainerTracks.ToTechInfo([
            new(ContainerTrackKind.Video, "video/hevc", 1920, 1080, colorTransfer, null, null)
        ], TimeSpan.FromMinutes(10));

        Assert.NotNull(tech);
        Assert.Equal(expected, tech!.DynamicRange);
    }

    [Theory]
    [InlineData("audio/ac3", "ac3")]
    [InlineData("audio/eac3", "eac3")]
    [InlineData("audio/eac3-joc", "eac3")]
    [InlineData("audio/true-hd", "truehd")]
    [InlineData("audio/vnd.dts", "dts")]
    [InlineData("audio/vnd.dts.hd", "dts")]
    [InlineData("audio/vnd.dts.hd;profile=ma", "dts")]
    [InlineData("audio/mp4a-latm", "aac")]
    [InlineData("audio/mpeg", "mp3")]
    [InlineData("audio/raw", "pcm")]
    [InlineData("audio/x-flac", "flac")]
    [InlineData("audio/opus", "opus")]
    [InlineData("audio/vnd.custom", "custom")]
    public void Maps_audio_mime_types(string mime, string expectedCodec)
    {
        var tech = ContainerTracks.ToTechInfo([
            new(ContainerTrackKind.Video, "video/avc", 1920, 1080, 3, null, null),
            new(ContainerTrackKind.Audio, mime, null, null, null, 2, "en")
        ], TimeSpan.FromMinutes(5));

        Assert.NotNull(tech);
        Assert.Equal(expectedCodec, tech!.AudioCodec);
        Assert.Equal(expectedCodec, ContainerTracks.AudioCodecName(mime));
    }

    [Fact]
    public void Returns_null_when_no_video_track_exists()
    {
        var tech = ContainerTracks.ToTechInfo([
            new(ContainerTrackKind.Audio, "audio/mp4a-latm", null, null, null, 2, "en"),
            new(ContainerTrackKind.Text, "application/x-subrip", null, null, null, null, "en")
        ], TimeSpan.FromMinutes(5));

        Assert.Null(tech);
    }
}
