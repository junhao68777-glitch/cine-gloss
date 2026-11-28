using CineGloss.Core.Subtitles;
using CineGloss.Infrastructure.Subtitles.Mp4;
using CineGloss.Infrastructure.Subtitles.Text;

namespace CineGloss.Infrastructure.Tests.Subtitles;

public sealed class Mp4SubtitleReaderTests
{
    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    [Fact]
    public void Lists_mov_text_track()
    {
        using var stream = File.OpenRead(Path.Combine(TestPaths.SamplesDir, "sample.mp4"));
        var reader = Mp4SubtitleReader.Open(stream);

        var track = Assert.Single(reader.Tracks);
        Assert.Equal("mp4:3", track.Id);
        Assert.Equal("eng", track.Language);
        Assert.Equal(SubtitleFormat.MovText, track.Format);
        Assert.Equal(3, track.ContainerTrackNumber);
        Assert.Equal("mp4-1", track.ExtractorVersion);
    }

    [Fact]
    public void Matches_source_srt()
    {
        using var stream = File.OpenRead(Path.Combine(TestPaths.SamplesDir, "sample.mp4"));
        var result = Mp4SubtitleReader.Open(stream).Read(["mp4:3"], null, TestToken);

        Assert.Equal("mp4", result.Method);
        Assert.Empty(result.Failures);
        var actual = result.Cues["mp4:3"];

        var expectedText = File.ReadAllText(Path.Combine(TestPaths.SamplesDir, "external", "clip.srt"));
        var expected = Cues.Build(SrtParser.Parse(expectedText));
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Video_without_subtitles_has_no_tracks()
    {
        using var stream = File.OpenRead(Path.Combine(TestPaths.SamplesDir, "external", "clip.mp4"));
        Assert.Empty(Mp4SubtitleReader.Open(stream).Tracks);
    }
}
