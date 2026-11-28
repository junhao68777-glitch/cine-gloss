using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Mpv;
using CineGloss.Infrastructure.Playback;
using CineGloss.Infrastructure.Subtitles;
using CineGloss.Infrastructure.Tests.Mpv;

namespace CineGloss.Infrastructure.Tests.Subtitles;

public sealed class SubtitleTimingTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("sample.mkv", "mkv:4")]
    [InlineData("sample.mkv", "mkv:5")]
    [InlineData("sample.mp4", "mp4:3")]
    public async Task Reader_times_match_engine_within_fifty_ms(string sampleFile, string trackId)
    {
        var path = Path.Combine(TestPaths.SamplesDir, sampleFile);
        var video = new LocalFileVideoSourceFactory().TryCreate(path)!;
        var source = new LocalSubtitleSource(video);
        var tracks = await source.ListTracksAsync(TestToken);
        var track = Assert.Single(tracks, t => t.Id == trackId);
        var read = await source.ReadCuesAsync([trackId], null, TestToken);
        var cues = read.Cues[trackId];

        await using var engine = new MpvPlaybackEngine([new("vo", "null"), new("ao", "null"), new("hwdec", "no")]);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        deadline.CancelAfter(Timeout);
        await engine.OpenAsync(video, null, deadline.Token);

        var loaded = await engine.WaitForAsync(s => s.IsLoaded && s.HasStarted && s.Tracks.Count > 0, Timeout);
        engine.SetPaused(true);
        await engine.WaitForAsync(s => s.IsPaused, Timeout);

        var mpvTrack = Assert.Single(loaded.Tracks,
            t => t.Kind == MediaTrackKind.Subtitle && !t.IsExternal && t.SourceId == track.ContainerTrackNumber);
        engine.SetEngineSubtitle(mpvTrack.Id, visible: false);
        await engine.WaitForAsync(s => s.SelectedSubtitleTrackId == mpvTrack.Id, Timeout);

        foreach (var index in new[] { 0, 5, 19 })
        {
            var cue = cues[index];
            var target = cue.Start + TimeSpan.FromMilliseconds(300);
            engine.Seek(target);
            var state = await engine.WaitForAsync(
                s => s.EngineSubtitle is { } sub && Math.Abs((sub.Start - cue.Start).TotalMilliseconds) <= 50,
                Timeout);
            Assert.True(Math.Abs((state.EngineSubtitle!.Start - cue.Start).TotalMilliseconds) <= 50);
        }
    }
}
