using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Player;

public sealed class PlayerSubtitlesListTests
{
    private static readonly Cue[] ThreeCues =
    [
        new(0, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), "Line A", null),
        new(1, TimeSpan.FromSeconds(4.5), TimeSpan.FromSeconds(6.5), "Line B", null),
        new(2, TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(9), "Line C", null),
    ];

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200; i++)
        {
            if (condition()) return;
            await Task.Delay(10);
        }
        Assert.True(condition());
    }

    private static async Task<(PlayerSubtitles Subs, FakePlaybackEngine Engine)> CreateAsync()
    {
        var source = new FakeSubtitleSource
        {
            Tracks =
            [
                new("mkv:4", "en", "English", false, SubtitleFormat.Srt) { ContainerTrackNumber = 4, ExtractorVersion = "mkv-1" },
                new("mkv:5", "en", "Short", false, SubtitleFormat.Srt) { ContainerTrackNumber = 5, ExtractorVersion = "mkv-1" },
            ]
        };
        source.Cues["mkv:4"] = ThreeCues;
        source.Cues["mkv:5"] = [ThreeCues[0]];
        var engine = new FakePlaybackEngine();
        var log = new RecordingLog();
        var session = new PlayerSession("m1", "Sample", new StubVideoSource(), null);
        var subs = new PlayerSubtitles(session, source, new SubtitleLoader(new MemorySubtitleCache(), log),
            engine, new ImmediateDispatcher(), log, new MemorySubtitleChoices(), new MemorySettings(), new ManualTimerFactory(), () => TimeSpan.Zero);
        subs.Start();
        await WaitUntilAsync(() => subs.Status == SubtitleLoadStatus.Ready);
        return (subs, engine);
    }

    [Fact]
    public async Task List_items_follow_mode()
    {
        var (subs, _) = await CreateAsync();
        await using var _ = subs;

        Assert.Equal(3, subs.ListItems.Count);
        Assert.Equal("00:02", subs.ListItems[0].StartText);
        Assert.Null(subs.ListItems[0].Line.StatusText);

        subs.SetMode(SubtitleDisplayMode.Bilingual);
        Assert.Equal("未翻译", subs.ListItems[0].Line.StatusText);

        subs.SetMode(SubtitleDisplayMode.Translation);
        Assert.True(subs.ListItems[0].Line.ShowFallbackTag);
    }

    [Fact]
    public async Task List_rebuilds_on_track_change()
    {
        var (subs, _) = await CreateAsync();
        await using var _ = subs;

        Assert.Equal(3, subs.ListItems.Count);
        subs.SelectTrack("mkv:5");
        Assert.Single(subs.ListItems);
    }

    [Fact]
    public async Task Current_list_index_tracks_reference_cue()
    {
        var (subs, _) = await CreateAsync();
        await using var _ = subs;

        subs.OnPlaybackState(PlaybackState.Initial with { IsLoaded = true, IsPaused = true, Position = TimeSpan.Zero });
        Assert.Null(subs.CurrentListIndex);

        subs.OnPlaybackState(PlaybackState.Initial with { IsLoaded = true, IsPaused = true, Position = TimeSpan.FromSeconds(3) });
        Assert.Equal(0, subs.CurrentListIndex);

        subs.OnPlaybackState(PlaybackState.Initial with { IsLoaded = true, IsPaused = true, Position = TimeSpan.FromSeconds(4.2) });
        Assert.Equal(0, subs.CurrentListIndex);

        subs.OnPlaybackState(PlaybackState.Initial with { IsLoaded = true, IsPaused = true, Position = TimeSpan.FromSeconds(5) });
        Assert.Equal(1, subs.CurrentListIndex);
    }

    [Fact]
    public async Task JumpTo_seeks_cue_start()
    {
        var (subs, engine) = await CreateAsync();
        await using var _ = subs;

        subs.JumpTo(2);
        Assert.Equal((nameof(IPlaybackEngine.Seek), (object)TimeSpan.FromSeconds(7)), Assert.Single(engine.Calls));
    }

    [Fact]
    public async Task JumpTo_moves_loop()
    {
        var (subs, engine) = await CreateAsync();
        await using var _ = subs;

        subs.OnPlaybackState(PlaybackState.Initial with { IsLoaded = true, IsPaused = true, Position = TimeSpan.FromSeconds(3) });
        subs.ToggleLoop();
        engine.Calls.Clear();

        subs.JumpTo(2);
        Assert.Equal([
            (nameof(IPlaybackEngine.SetLoop), ((TimeSpan?)TimeSpan.FromSeconds(7), (TimeSpan?)TimeSpan.FromSeconds(9))),
            (nameof(IPlaybackEngine.Seek), (object)TimeSpan.FromSeconds(7))
        ], engine.Calls);
    }

    private sealed class StubVideoSource : IVideoSource
    {
        public string PlaybackUri => "v.mkv";
        public VideoIdentity Identity { get; } = new("v.mkv", 1024, DateTimeOffset.FromUnixTimeMilliseconds(1_700_000_000_000));
        public ValueTask<Stream> OpenReadAsync(CancellationToken ct) => throw new NotSupportedException();
    }
}
