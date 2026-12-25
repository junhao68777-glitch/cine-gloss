using CineGloss.Core.Playback;
using CineGloss.Presentation.Text;

namespace CineGloss.Presentation.Tests.Text;

public sealed class TextFormatTests
{
    [Theory]
    [InlineData(65, "01:05")]
    [InlineData(3725, "1:02:05")]
    public void Playback_time(int seconds, string expected) => Assert.Equal(expected, TimeText.Format(TimeSpan.FromSeconds(seconds)));

    [Theory]
    [InlineData("1", "5.1", null, "ac3", null, 6, null, "5.1 · AC3 5.1")]
    [InlineData("2", null, "en", "eac3", null, 6, null, "en · E-AC3 5.1")]
    [InlineData("3", null, null, "dts", "DTS-HD MA", 8, null, "音轨 3 · DTS-HD MA 7.1")]
    [InlineData("1", null, null, "truehd", null, null, null, "音轨 1 · TrueHD")]
    [InlineData("0:1", null, "und", "aac", null, 2, 1, "音轨 1 · AAC 2.0")]
    [InlineData("0:2", null, "en", "eac3", null, 6, 2, "en · E-AC3 5.1")]
    public void Audio_track_label(string id, string? title, string? language, string codec, string? profile, int? channels, int? ordinal, string expected) =>
        Assert.Equal(expected, AudioTrackLabel.Format(new MediaTrack(id, MediaTrackKind.Audio, title, language, codec, profile,
            channels, false, false, false, false), ordinal));
}
