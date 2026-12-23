using System.Net;
using System.Net.Http.Headers;
using System.Text;
using CineGloss.Core.Abstractions;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Subtitles;
using CineGloss.Infrastructure.MediaServers;
using CineGloss.Infrastructure.MediaServers.Http;
using CineGloss.Infrastructure.Playback;
using CineGloss.Infrastructure.Subtitles;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Subtitles;

public sealed class ServerSubtitleSourceTests : IDisposable
{
    private readonly string directory = TestPaths.NewTempDirectory();

    [Theory]
    [InlineData("sample.mkv")]
    [InlineData("sample.mp4")]
    public async Task Embedded_tracks_match_local_read(string filename)
    {
        var ct = TestContext.Current.CancellationToken;
        var path = Path.Combine(TestPaths.SamplesDir, filename);
        using var http = new MediaServerHttp(new FakeHandler(File.ReadAllBytes(path), null, false));
        var video = CreateVideo(http, Path.GetExtension(path)[1..], new FileInfo(path).Length);
        Assert.DoesNotContain(video.Connection.AccessToken, video.PlaybackUri);
        var remote = new ServerSubtitleSource(video, directory);
        var local = new LocalSubtitleSource(new LocalFileVideoSource(path));
        var tracks = await local.ListTracksAsync(ct);
        Assert.Equal(tracks.ToArray(), (await remote.ListTracksAsync(ct)).ToArray());
        var ids = tracks.Select(track => track.Id).ToArray();
        var localRead = await local.ReadCuesAsync(ids, null, ct);
        var remoteRead = await remote.ReadCuesAsync(ids, null, ct);
        Assert.NotEmpty(localRead.Cues);
        Assert.Equal(localRead.Cues.Keys, remoteRead.Cues.Keys);
        foreach (var id in localRead.Cues.Keys)
        {
            Assert.Equal(localRead.Cues[id].ToArray(), remoteRead.Cues[id].ToArray());
            Assert.Equal(SourceHash.Compute(localRead.Cues[id]), SourceHash.Compute(remoteRead.Cues[id]));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task External_srt_downloads_or_reports_failure_for_affected_track(bool fail)
    {
        var ct = TestContext.Current.CancellationToken;
        var file = Path.Combine(TestPaths.SamplesDir, "external", "clip.srt");
        var bytes = await File.ReadAllBytesAsync(file, ct);
        using var http = new MediaServerHttp(new FakeHandler([], bytes, fail));
        var source = new ServerSubtitleSource(CreateVideo(http, "unknown", 0), directory);
        var tracks = await source.ListTracksAsync(ct);
        var track = Assert.Single(tracks);
        Assert.True(track.IsServerFile);
        Assert.StartsWith(directory, track.ExternalPath);
        var result = await source.ReadCuesAsync([track.Id], null, ct);
        if (fail)
            Assert.Equal(nameof(MediaServerException), result.Failures[track.Id]);
        else
        {
            var local = await ExternalSubtitleFile.ReadAsync(track with { ExternalPath = file }, ct);
            Assert.Equal(local.ToArray(), result.Cues[track.Id].ToArray());
        }
    }

    [Fact]
    public async Task List_retries_failed_external_download()
    {
        var ct = TestContext.Current.CancellationToken;
        var file = Path.Combine(TestPaths.SamplesDir, "external", "clip.srt");
        var bytes = await File.ReadAllBytesAsync(file, ct);
        var handler = new FakeHandler([], bytes, fail: true);
        using var http = new MediaServerHttp(handler);
        var source = new ServerSubtitleSource(CreateVideo(http, "unknown", 0), directory);

        var firstTracks = await source.ListTracksAsync(ct);
        var id = Assert.Single(firstTracks).Id;
        var firstRead = await source.ReadCuesAsync([id], null, ct);
        Assert.True(firstRead.Failures.ContainsKey(id));

        handler.Fail = false;
        await source.ListTracksAsync(ct);
        var result = await source.ReadCuesAsync([id], null, ct);
        Assert.Empty(result.Failures);
        Assert.NotEmpty(result.Cues[id]);
    }

    private static ServerVideoSource CreateVideo(MediaServerHttp http, string container, long size)
    {
        var client = new JellyfinClient(http, new("device", "1", () => "id"), new Log());
        return new("cinegloss-server://nas/episode", new("m1", 1, "episode", "source", container, size, DateTimeOffset.UnixEpoch),
            new(ServerKind.Jellyfin, "http://nas.invalid", "user", "secret-token"), client, http.Client);
    }

    public void Dispose() => Directory.Delete(directory, recursive: true);
    private sealed class Log : IAppLog { public void Write(string eventName, string fields) { } }

    private sealed class FakeHandler(byte[] video, byte[]? srt, bool fail) : HttpMessageHandler
    {
        public bool Fail { get; set; } = fail;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.Headers.Range is { } header)
            {
                var range = Assert.Single(header.Ranges);
                var start = (int)range.From!.Value;
                var end = (int)range.To!.Value;
                var bytes = new ByteArrayContent(video[start..(end + 1)]);
                bytes.Headers.ContentRange = new ContentRangeHeaderValue(start, end, video.Length);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = bytes });
            }
            if (request.RequestUri!.AbsolutePath.Contains("/Subtitles/", StringComparison.Ordinal))
                return Task.FromResult(new HttpResponseMessage(Fail ? HttpStatusCode.NotFound : HttpStatusCode.OK) { Content = new ByteArrayContent(srt!) });
            const string empty = """{"Id":"episode","Type":"Episode","Name":"Sample"}""";
            const string external = """{"Id":"episode","Type":"Episode","Name":"Sample","MediaSources":[{"Id":"source","MediaStreams":[{"Index":2,"Type":"Subtitle","IsExternal":true,"Language":"eng","Codec":"srt","Path":"/sample/clip.srt"}]}]}""";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                { Content = new StringContent(srt is null ? empty : external, Encoding.UTF8, "application/json") });
        }
    }
}
