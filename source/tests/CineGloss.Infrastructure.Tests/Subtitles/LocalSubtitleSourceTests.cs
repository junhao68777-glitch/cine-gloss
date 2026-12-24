using System.Text;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.Playback;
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

    [Fact]
    public async Task External_subtitles_are_read_through_the_file_access()
    {
        const string videoAddress = "cinegloss-local://3/Movies/Sample.mkv";
        const string subtitleAddress = "cinegloss-local://3/Movies/Sample.en.srt";
        var sampleBytes = await File.ReadAllBytesAsync(Path.Combine(TestPaths.SamplesDir, "sample.mkv"), TestToken);
        var srtBytes = Encoding.UTF8.GetBytes("1\n00:00:01,000 --> 00:00:03,000\nHello from fake access\n");
        var fakeFiles = new MemoryLocalFileAccess(
            [new LocalSiblingFile("Sample.en.srt", subtitleAddress)],
            new Dictionary<string, byte[]>(StringComparer.Ordinal) { [subtitleAddress] = srtBytes });
        var video = new MemoryVideoSource(videoAddress, sampleBytes);
        var source = new LocalSubtitleSource(video, fakeFiles);

        var tracks = await source.ListTracksAsync(TestToken);
        var ext = Assert.Single(tracks, t => t.Id == "file:Sample.en.srt");
        var read = await source.ReadCuesAsync([ext.Id], null, TestToken);

        var cue = Assert.Single(read.Cues[ext.Id]);
        Assert.Equal("Hello from fake access", cue.Text);
    }

    private sealed class MemoryVideoSource(string path, byte[] bytes) : IVideoSource
    {
        public string PlaybackUri => path;
        public VideoIdentity Identity => new(path, bytes.Length, DateTimeOffset.UnixEpoch);
        public ValueTask<Stream> OpenReadAsync(CancellationToken ct) => ValueTask.FromResult<Stream>(new MemoryStream(bytes, writable: false));
    }

    private sealed class MemoryLocalFileAccess(IReadOnlyList<LocalSiblingFile> subtitles, Dictionary<string, byte[]> contents) : ILocalFileAccess
    {
        public IReadOnlyList<MediaFileInfo>? ListVideos(string rootPath, IProgress<int>? checkedFiles, CancellationToken ct) => [];
        public bool Exists(string path) => contents.ContainsKey(path);
        public MediaFileInfo? Find(string path) => null;
        public Stream OpenRead(string path) => new MemoryStream(contents[path], writable: false);
        public IReadOnlyList<LocalSiblingFile> ListSubtitles(string videoPath) => subtitles;
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);
}
