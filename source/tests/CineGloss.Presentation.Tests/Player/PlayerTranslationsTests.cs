using CineGloss.Core.Abstractions;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Core.Translation.Reference;
using CineGloss.Presentation.Player.Translation;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Player;

public sealed class PlayerTranslationsTests
{
    [Fact]
    public void Request_carries_reference()
    {
        var (queue, _, _, _) = CreateQueue();
        using var queueScope = queue;
        using var translations = new PlayerTranslations("m1", queue, new ImmediateDispatcher());
        translations.SetTrack(SampleTrack());
        var reference = new PreparedReference("zh", "简体中文", [], TimeSpan.Zero, "fp");
        translations.SetReference(new ReferenceState.Ready(reference));
        var withReference = Assert.IsType<TranslationJobRequest>(translations.CreateRequest("Episode", 0, false));
        Assert.Same(reference, withReference.Reference);
        Assert.Null(withReference.ReferenceSkip);

        translations.SetReference(new ReferenceState.Unavailable(ReferenceSkipReason.TimingMismatch));
        var skipped = Assert.IsType<TranslationJobRequest>(translations.CreateRequest("Episode", 0, false));
        Assert.Null(skipped.Reference);
        Assert.Equal(ReferenceSkipReason.TimingMismatch, skipped.ReferenceSkip);
    }

    private static LoadedSubtitleTrack SampleTrack(string hash = "hash-1")
    {
        var track = new SubtitleTrack("t1", "eng", "English", false, SubtitleFormat.Srt);
        Cue[] cues =
        [
            new(0, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3), "Hello world", null),
            new(1, TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(6), "Good morning", null)
        ];
        return new LoadedSubtitleTrack(track, cues, hash);
    }

    private static (TranslationQueue Queue, FakeChatTransport Transport, MemoryTranslationStore Store, MemorySettings Settings) CreateQueue()
    {
        var settings = new MemorySettings();
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        var transport = new FakeChatTransport();
        var store = new MemoryTranslationStore();
        var queue = new TranslationQueue(
            transport,
            store,
            () => null,
            settings,
            secrets,
            new ManualDelay(),
            new FixedClock(),
            new RecordingLog(),
            () => 0.5);
        return (queue, transport, store, settings);
    }

    [Fact]
    public async Task Results_event_updates_result_for()
    {
        var (queue, transport, _, _) = CreateQueue();
        using var _ = queue;
        transport.EnqueueContent("""{"items":[{"id":0,"translation":"你好世界","glosses":[]},{"id":1,"translation":"早上好","glosses":[]}]}""");

        using var pt = new PlayerTranslations("m1", queue, new ImmediateDispatcher());
        var track = SampleTrack();
        pt.SetTrack(track);

        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        pt.Changed += (_, _) =>
        {
            if (pt.ResultFor(0) is not null && pt.ResultFor(1) is not null)
                completed.TrySetResult();
        };

        queue.Start(new TranslationJobRequest("m1", "Sample", track.Track.Id, track.Cues, track.SourceHash, 0, false));
        await completed.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal("你好世界", pt.ResultFor(0)?.Translation);
        Assert.Equal("早上好", pt.ResultFor(1)?.Translation);
    }

    [Fact]
    public async Task Is_translating_only_while_job_active_and_cue_missing()
    {
        var (queue, transport, _, _) = CreateQueue();
        using var _ = queue;
        var gate = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        transport.Enqueue(_ =>
        {
            var content = gate.Task.GetAwaiter().GetResult();
            return
            [
                new ChatStreamUpdate.Content(content),
                new ChatStreamUpdate.Completed(ChatFinish.Stop, "stop", new ChatUsage(10, 10, 0, 0, 10))
            ];
        });

        using var pt = new PlayerTranslations("m1", queue, new ImmediateDispatcher());
        var track = SampleTrack();
        pt.SetTrack(track);
        Assert.False(pt.IsTranslating(0));

        var running = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        pt.Changed += (_, _) =>
        {
            if (pt.IsTranslating(0))
                running.TrySetResult();
        };

        queue.Start(new TranslationJobRequest("m1", "Sample", track.Track.Id, track.Cues, track.SourceHash, 0, false));
        await running.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.True(pt.IsTranslating(0));

        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        pt.Changed += (_, _) =>
        {
            if (pt.ResultFor(0) is not null && !pt.IsTranslating(0))
                done.TrySetResult();
        };

        gate.SetResult("""{"items":[{"id":0,"translation":"你好","glosses":[]},{"id":1,"translation":"早安","glosses":[]}]}""");
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.False(pt.IsTranslating(0));
    }

    [Fact]
    public void Old_config_ready_is_used()
    {
        var (queue, _, store, _) = CreateQueue();
        using var _ = queue;
        var track = SampleTrack("hash-old");
        var rev = store.CreateBuilding(track.SourceHash, "old-fp", "old-key", null, 2, DateTimeOffset.UnixEpoch, null);
        store.SaveResults(rev.Id, [new CueResult(0, "旧译文", [])]);
        store.Promote(rev.Id);

        using var pt = new PlayerTranslations("m1", queue, new ImmediateDispatcher());
        pt.SetTrack(track);

        Assert.Equal(DisplaySource.OldConfig, pt.Display.Source);
        Assert.Equal("旧译文", pt.ResultFor(0)?.Translation);
    }

    [Fact]
    public async Task Other_track_progress_does_not_change_display()
    {
        var (queue, transport, store, _) = CreateQueue();
        using var ownedQueue = queue;
        using var pt = new PlayerTranslations("m1", queue, new ImmediateDispatcher());
        var current = SampleTrack();
        var other = current with { Track = current.Track with { Id = "t2" }, SourceHash = "hash-2" };
        var revision = store.CreateBuilding(current.SourceHash, "fp", "key", null, 2, DateTimeOffset.UnixEpoch, null);
        store.SaveResults(revision.Id, [new CueResult(0, "当前译文", [])]);
        store.Promote(revision.Id);
        pt.SetTrack(current);
        var display = pt.Display;
        var key = new TranslationJobKey("m1", other.Track.Id);
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        pt.Changed += (_, _) =>
        {
            if (queue.Snapshot(key)?.State == JobState.Completed)
                completed.TrySetResult();
        };
        transport.EnqueueContent("""{"items":[{"id":0,"translation":"其他译文","glosses":[]},{"id":1,"translation":"早安","glosses":[]}]}""");
        queue.Start(new TranslationJobRequest(key.MediaId, "Sample", key.TrackId, other.Cues, other.SourceHash, 0, false));

        await completed.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Same(display, pt.Display);
        Assert.Equal("当前译文", pt.ResultFor(0)?.Translation);
        pt.SetTrack(other);
        Assert.Equal("其他译文", pt.ResultFor(0)?.Translation);
        Assert.Single(transport.Requests);
    }
}
