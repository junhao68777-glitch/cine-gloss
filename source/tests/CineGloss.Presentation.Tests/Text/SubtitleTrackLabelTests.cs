using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Text;

namespace CineGloss.Presentation.Tests.Text;

public sealed class SubtitleTrackLabelTests
{
    [Fact]
    public void Short_labels()
    {
        Assert.Equal("SDH · SRT", SubtitleTrackLabel.Short(new("mkv:4", "en", "SDH", false, SubtitleFormat.Srt)));
        Assert.Equal("英语 · ASS", SubtitleTrackLabel.Short(new("mkv:5", "eng", null, false, SubtitleFormat.Ass)));
        Assert.Equal("外挂 srt", SubtitleTrackLabel.Short(
            new("file:ep.en.srt", "en", "ep.en.srt", false, SubtitleFormat.Srt) { IsExternal = true }));
    }

    [Fact]
    public void Formats_labels_according_to_spec()
    {
        var full = new SubtitleTrack("mkv:4", "en", "Full", false, SubtitleFormat.Srt);
        var untitledEnglish = new SubtitleTrack("mkv:3", "eng", null, false, SubtitleFormat.Srt);
        var externalForced = new SubtitleTrack("file:ep.en.forced.srt", "en", "ep.en.forced.srt", true, SubtitleFormat.Srt) { IsExternal = true };
        var pgs = new SubtitleTrack("mkv:8", "eng", null, false, SubtitleFormat.Graphic);
        var zlib = new SubtitleTrack("mkv:7", "en", "Zlib", false, SubtitleFormat.Srt);
        var untitledUnknownAss = new SubtitleTrack("mkv:9", null, null, false, SubtitleFormat.Ass);

        Assert.Equal("Full · SRT · 20 条 · 自动选择", SubtitleTrackLabel.Format(full, 20, isAuto: true, failed: false));
        Assert.Equal("英语 · SRT · 415 条", SubtitleTrackLabel.Format(untitledEnglish, 415, false, false));
        Assert.Equal("ep.en.forced.srt · SRT · 外挂 · 强制 · 3 条", SubtitleTrackLabel.Format(externalForced, 3, false, false));
        Assert.Equal("英语 · 图形字幕，不能翻译", SubtitleTrackLabel.Format(pgs, null, false, false));
        Assert.Equal("Zlib · SRT · 读取失败", SubtitleTrackLabel.Format(zlib, null, false, true));
        Assert.Equal("未标注语言 · ASS", SubtitleTrackLabel.Format(untitledUnknownAss, null, false, false));
    }
}
