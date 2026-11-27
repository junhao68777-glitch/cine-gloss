using CineGloss.Presentation.Text;

namespace CineGloss.Presentation.Tests.Text;

public sealed class AudioOutputTextTests
{
    [Theory]
    [InlineData("truehd", "spdif-truehd", 8, "7.1", "直通：TrueHD")]
    [InlineData("eac3", "spdif-eac3", 2, "stereo", "直通：E-AC3")]
    [InlineData("flac", "s32", 8, "7.1", "PCM 7.1")]
    [InlineData("ac3", "floatp", 6, "5.1(side)", "PCM 5.1")]
    [InlineData("aac", "floatp", 2, "stereo", "PCM 2.0")]
    public void Formats_the_actual_output(string codec, string format, int channels, string layout, string expected) =>
        Assert.Equal(expected, AudioOutputText.Format(new(codec, format, channels, layout)));

    [Fact]
    public void Missing_output_has_no_label() => Assert.Null(AudioOutputText.Format(null));
}
