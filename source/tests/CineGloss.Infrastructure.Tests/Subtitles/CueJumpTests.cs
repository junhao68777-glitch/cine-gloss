using CineGloss.Core.Subtitles;
using CineGloss.Infrastructure.Mpv;
using CineGloss.Infrastructure.Playback;
using CineGloss.Infrastructure.Subtitles;
using CineGloss.Infrastructure.Tests.Mpv;

namespace CineGloss.Infrastructure.Tests.Subtitles;

public sealed class CueJumpTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Next_and_previous_land_on_cue_start()
    {
        var path = Path.Combine(TestPaths.SamplesDir, "sample.mkv");
        var video = new LocalFileVideoSourceFactory().TryCreate(path)!;
        var source = new LocalSubtitleSource(video);
        var read = await source.ReadCuesAsync(["mkv:4"], null, TestToken);
        var timeline = new CueTimeline(read.Cues["mkv:4"]);

        await using var engine = new MpvPlaybackEngine([new("vo", "null"), new("ao", "null"), new("hwdec", "no")]);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        deadline.CancelAfter(Timeout);
        await engine.OpenAsync(video, null, deadline.Token);

        await engine.WaitForAsync(s => s.HasStarted, Timeout);
        engine.SetPaused(true);
        await engine.WaitForAsync(s => s.IsPaused, Timeout);
        engine.Seek(TimeSpan.Zero);
        var current = await engine.WaitForAsync(s => s.IsPaused && s.Position.TotalMilliseconds <= 10, Timeout);

        for (var i = 0; i < 3; i++)
        {
            var target = CueNavigation.Next(timeline, current.Position);
            Assert.NotNull(target);
            engine.Seek(target.Start);
            current = await engine.WaitForAsync(
                s => s.IsPaused && Math.Abs((s.Position - target.Start).TotalMilliseconds) <= 1, Timeout);
            Assert.True(Math.Abs((current.Position - target.Start).TotalMilliseconds) <= 1);
        }

        var prev = CueNavigation.Previous(timeline, current.Position);
        Assert.NotNull(prev);
        engine.Seek(prev.Start);
        current = await engine.WaitForAsync(
            s => s.IsPaused && Math.Abs((s.Position - prev.Start).TotalMilliseconds) <= 1, Timeout);
        Assert.True(Math.Abs((current.Position - prev.Start).TotalMilliseconds) <= 1);
    }
}
