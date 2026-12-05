using CineGloss.Core.Subtitles;
using CineGloss.Infrastructure.Subtitles;

namespace CineGloss.Infrastructure.Tests.Subtitles;

public sealed class ExternalSubtitleFinderTests : IDisposable
{
    private readonly string _dir = TestPaths.NewTempDirectory();

    [Fact]
    public void Finds_files_starting_with_video_name()
    {
        var video = Path.Combine(_dir, "ep.mkv");
        File.WriteAllBytes(video, []);
        File.WriteAllText(Path.Combine(_dir, "ep.srt"), "");
        File.WriteAllText(Path.Combine(_dir, "ep.en.forced.srt"), "");
        File.WriteAllText(Path.Combine(_dir, "ep.zh.ass"), "");
        File.WriteAllText(Path.Combine(_dir, "episode.srt"), "");
        File.WriteAllText(Path.Combine(_dir, "ep.txt"), "");

        var tracks = ExternalSubtitleFinder.Find(video);

        Assert.Collection(tracks,
            t =>
            {
                Assert.Equal("file:ep.en.forced.srt", t.Id);
                Assert.Equal("en", t.Language);
                Assert.True(t.IsForced);
                Assert.True(t.IsExternal);
                Assert.Equal(SubtitleFormat.Srt, t.Format);
                Assert.Equal(Path.GetFullPath(Path.Combine(_dir, "ep.en.forced.srt")), t.ExternalPath);
                Assert.Equal("srt-2", t.ExtractorVersion);
            },
            t =>
            {
                Assert.Equal("file:ep.srt", t.Id);
                Assert.Null(t.Language);
                Assert.False(t.IsForced);
                Assert.Equal(SubtitleFormat.Srt, t.Format);
            },
            t =>
            {
                Assert.Equal("file:ep.zh.ass", t.Id);
                Assert.Null(t.Language);
                Assert.False(t.IsForced);
                Assert.Equal(SubtitleFormat.Ass, t.Format);
                Assert.Equal("ass-2", t.ExtractorVersion);
            });
    }

    [Fact]
    public void Records_suffix_and_new_versions()
    {
        var video = Path.Combine(_dir, "a.mkv");
        File.WriteAllText(Path.Combine(_dir, "a.chs&eng.ass"), "");
        File.WriteAllText(Path.Combine(_dir, "a.srt"), "");

        var tracks = ExternalSubtitleFinder.Find(video);

        Assert.Equal([(".chs&eng.ass", "ass-2"), (".srt", "srt-2")],
            tracks.Select(track => (track.ExternalSuffix, track.ExtractorVersion)));
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);
}
