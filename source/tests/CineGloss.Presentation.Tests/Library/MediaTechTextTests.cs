using CineGloss.Core.Library;
using CineGloss.Presentation.Library;

namespace CineGloss.Presentation.Tests.Library;

public sealed class MediaTechTextTests
{
    [Fact]
    public void Tags_for_4k_hdr10_eac3_with_subtitles()
    {
        var tech = new MediaTechInfo(3840, 2160, VideoDynamicRange.Hdr10, "eac3", 6, 2, TimeSpan.FromMinutes(55));
        Assert.Equal(["4K", "HDR10", "E-AC-3 5.1", "英文字幕 2 条"], MediaTechText.Tags(tech));
    }

    [Fact]
    public void Spec_tags_mark_the_key_tag_and_add_the_certification()
    {
        var hdr = new MediaTechInfo(3840, 2160, VideoDynamicRange.Hdr10, "eac3", 6, 1, null);
        Assert.Equal(
            [new SpecTag("4K", false), new SpecTag("HDR10", true), new SpecTag("E-AC-3 5.1", false),
             new SpecTag("英文字幕 1 条", false), new SpecTag("TV-MA", false)],
            MediaTechText.SpecTags(hdr, "TV-MA"));

        var sdr4k = new MediaTechInfo(3840, 2160, VideoDynamicRange.Sdr, null, null, 0, null);
        Assert.Equal([new SpecTag("4K", true)], MediaTechText.SpecTags(sdr4k, null));

        var hd = new MediaTechInfo(1920, 1080, VideoDynamicRange.Sdr, "aac", 2, 0, null);
        Assert.All(MediaTechText.SpecTags(hd, "PG-13"), tag => Assert.False(tag.IsKey));
    }

    [Fact]
    public void File_cells_describe_video_audio_and_subtitles()
    {
        var tech = new MediaTechInfo(3840, 2160, VideoDynamicRange.DolbyVision, "truehd", 8, 0, null);
        Assert.Equal(
            [new FactItem("视频", "4K · 3840×2160 · 杜比视界"), new FactItem("音频", "TrueHD 7.1"), new FactItem("字幕", "没有英文字幕")],
            MediaTechText.FileCells(tech));
        Assert.Empty(MediaTechText.FileCells(null));
    }

    [Theory]
    [InlineData(3840, 2160, "4K")]
    [InlineData(3840, 1600, "4K")]
    [InlineData(1920, 1080, "1080p")]
    [InlineData(1280, 720, "720p")]
    [InlineData(640, 360, "360p")]
    public void Resolution_buckets(int width, int height, string expected)
    {
        var tags = MediaTechText.Tags(new MediaTechInfo(width, height, VideoDynamicRange.Sdr, null, null, 0, null));
        Assert.Equal([expected], tags);
    }

    [Fact]
    public void Dynamic_range_labels()
    {
        Assert.Equal(["杜比视界"], MediaTechText.Tags(new MediaTechInfo(null, null, VideoDynamicRange.DolbyVision, null, null, 0, null)));
        Assert.Equal(["HLG"], MediaTechText.Tags(new MediaTechInfo(null, null, VideoDynamicRange.Hlg, null, null, 0, null)));
        Assert.Empty(MediaTechText.Tags(new MediaTechInfo(null, null, VideoDynamicRange.Sdr, null, null, 0, null)));
    }

    [Theory]
    [InlineData("ac3", 6, "AC-3 5.1")]
    [InlineData("eac3", 8, "E-AC-3 7.1")]
    [InlineData("truehd", 8, "TrueHD 7.1")]
    [InlineData("dts", 6, "DTS 5.1")]
    [InlineData("aac", 2, "AAC 2.0")]
    [InlineData("flac", 2, "FLAC 2.0")]
    [InlineData("opus", 4, "Opus 4 声道")]
    [InlineData("vorbis", 2, "VORBIS 2.0")]
    public void Audio_names_and_channels(string codec, int channels, string expected)
    {
        var tags = MediaTechText.Tags(new MediaTechInfo(null, null, VideoDynamicRange.Sdr, codec, channels, 0, null));
        Assert.Equal([expected], tags);
    }

    [Fact]
    public void No_subtitle_tag_when_zero()
    {
        var tags = MediaTechText.Tags(new MediaTechInfo(1920, 1080, VideoDynamicRange.Sdr, "aac", 2, 0, null));
        Assert.DoesNotContain(tags, t => t.Contains("字幕"));
    }

    [Fact]
    public void Null_tech_has_no_tags() => Assert.Empty(MediaTechText.Tags(null));
}
