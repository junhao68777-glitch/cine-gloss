using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Player;

public sealed class SubtitleAutoRetryTests
{
    private static readonly Cue[] SampleCues = [new(0, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3), "Hello", null)];

    private static PlayerSession CreateSession() => new("m1", "Sample", new StubVideoSource(), null);

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200; i++)
        {
            if (condition()) return;
            await Task.Delay(10);
        }
        Assert.True(condition(), "Timed out waiting for condition.");
    }

    [Fact]
    public async Task Retries_after_ping_succeeds()
    {
        var source = new FakeSubtitleSource
        {
            Tracks = [new("mkv:4", "eng", "Full", false, SubtitleFormat.Srt) { ContainerTrackNumber = 4, ExtractorVersion = "mkv-1" }],
            ListError = new IOException("lost")
        };
        source.Cues["mkv:4"] = SampleCues;
        var timers = new ManualTimerFactory();
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), source, new SubtitleLoader(new MemorySubtitleCache(), log),
            new FakePlaybackEngine(), new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), timers, () => TimeSpan.Zero);

        var pings = 0;
        using var retry = new SubtitleAutoRetry(subs, _ =>
        {
            pings++;
            if (pings <= 2)
                throw new HttpRequestException("offline");
            source.ListError = null;
            return Task.CompletedTask;
        }, timers);

        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Failed);

        timers.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(2, pings);
        Assert.Equal(SubtitleLoadStatus.Failed, subs.Status);

        timers.Advance(TimeSpan.FromSeconds(5));
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);
        Assert.Equal(3, pings);
    }

    [Fact]
    public async Task Stops_after_three_failed_retries()
    {
        var source = new FakeSubtitleSource
        {
            Tracks = [new("mkv:4", "eng", "Full", false, SubtitleFormat.Srt) { ContainerTrackNumber = 4, ExtractorVersion = "mkv-1" }],
            ListError = new IOException("lost")
        };
        var timers = new ManualTimerFactory();
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), source, new SubtitleLoader(new MemorySubtitleCache(), log),
            new FakePlaybackEngine(), new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), timers, () => TimeSpan.Zero);

        using var retry = new SubtitleAutoRetry(subs, _ => Task.CompletedTask, timers);

        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Failed);

        for (var i = 0; i < 5; i++)
        {
            timers.Advance(TimeSpan.FromSeconds(5));
            await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Failed);
        }

        Assert.Equal(1 + 3, source.ListCalls);

        retry.RetryNow();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Failed);
        Assert.Equal(1 + 3 + 1, source.ListCalls);
    }

    [Fact]
    public async Task Ignores_content_failures()
    {
        var source = new FakeSubtitleSource { ListError = new InvalidDataException("bad") };
        var timers = new ManualTimerFactory();
        var log = new RecordingLog();
        await using var subs = new PlayerSubtitles(CreateSession(), source, new SubtitleLoader(new MemorySubtitleCache(), log),
            new FakePlaybackEngine(), new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), timers, () => TimeSpan.Zero);

        var pings = 0;
        using var retry = new SubtitleAutoRetry(subs, _ => { pings++; return Task.CompletedTask; }, timers);

        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Failed);
        Assert.Equal(SubtitleFailureReason.Content, subs.FailureReason);

        timers.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal(0, pings);
    }

    private sealed class StubVideoSource : IVideoSource
    {
        public string PlaybackUri => "v.mkv";
        public VideoIdentity Identity { get; } = new("v.mkv", 1024, DateTimeOffset.FromUnixTimeMilliseconds(1_700_000_000_000));
        public ValueTask<Stream> OpenReadAsync(CancellationToken ct) => throw new NotSupportedException();
    }
}
