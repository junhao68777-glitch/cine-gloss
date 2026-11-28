using CineGloss.Infrastructure.Playback;
using CineGloss.Infrastructure.Subtitles;

namespace CineGloss.Infrastructure.Tests.Subtitles;

public sealed class LocalSubtitleSourceTests : IDisposable
{
    private static CancellationToken TestToken => TestContext.Current.CancellationToken;
    private readonly string _dir = TestPaths.NewTempDirectory();

    [Fact]
    public async Task Combines_embedded_and_external_tracks()
    {
        var videoPath = Path.Combine(_dir, "v.mkv");
        File.Copy(Path.Combine(TestPaths.SamplesDir, "sample.mkv"), videoPath);
        File.Copy(Path.Combine(TestPaths.SamplesDir, "external", "clip.srt"), Path.Combine(_dir, "v.srt"));

        var video = new LocalFileVideoSourceFactory().TryCreate(videoPath)!;
        var source = new LocalSubtitleSource(video);

        var tracks = await source.ListTracksAsync(TestToken);
        Assert.Equal(5, tracks.Count);
        Assert.All(tracks.Take(4), t => Assert.False(t.IsExternal));
        Assert.True(tracks[4].IsExternal);
        Assert.Equal("file:v.srt", tracks[4].Id);

        var read = await source.ReadCuesAsync(["file:v.srt"], null, TestToken);
        Assert.Equal("file", read.Method);
        Assert.Equal(20, read.Cues["file:v.srt"].Count);
    }

    [Fact]
    public async Task Reads_external_ass()
    {
        var videoPath = Path.Combine(TestPaths.SamplesDir, "external", "clip.mp4");
        var video = new LocalFileVideoSourceFactory().TryCreate(videoPath)!;
        var source = new LocalSubtitleSource(video);

        var tracks = await source.ListTracksAsync(TestToken);
        var ass = Assert.Single(tracks, t => t.Id == "file:clip.ass");
        var read = await source.ReadCuesAsync([ass.Id], null, TestToken);

        Assert.Equal(20, read.Cues[ass.Id].Count);
        Assert.All(read.Cues[ass.Id], c => Assert.False(string.IsNullOrEmpty(c.RawAss)));
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);
}
