using CineGloss.Core.Abstractions;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Shell;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Shell;

public sealed class TranslationTasksViewModelTests
{
    private static TranslationQueue CreateQueue(FakeChatTransport transport)
    {
        var settings = new MemorySettings();
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        return new TranslationQueue(
            transport, new MemoryTranslationStore(), () => null, settings, secrets,
            new ManualDelay(), new FixedClock(), new RecordingLog(), () => 0.5);
    }

    private static Cue[] MakeCues(int count) =>
        Enumerable.Range(0, count).Select(i => new Cue(i, TimeSpan.FromSeconds(i * 2), TimeSpan.FromSeconds(i * 2 + 1), $"Line {i}", null)).ToArray();

    [Fact]
    public void Hidden_without_jobs()
    {
        using var queue = CreateQueue(new FakeChatTransport());
        using var vm = new TranslationTasksViewModel(queue, new ImmediateDispatcher());
        Assert.False(vm.IsVisible);
        Assert.Empty(vm.Items);
    }

    [Fact]
    public void Rows_show_track_label()
    {
        var transport = new FakeChatTransport();
        transport.EnqueueHang();
        using var queue = CreateQueue(transport);
        using var vm = new TranslationTasksViewModel(queue, new ImmediateDispatcher());

        queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "h1", 0, false) { TrackLabel = "SDH · SRT" });

        Assert.Equal("SDH · SRT", Assert.Single(vm.Items).TrackLabel);
    }

    [Fact]
    public async Task Badge_counts_active_jobs()
    {
        var transport = new FakeChatTransport();
        transport.EnqueueHang();
        transport.EnqueueHang();
        using var queue = CreateQueue(transport);
        using var vm = new TranslationTasksViewModel(queue, new ImmediateDispatcher());

        var two = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        // Items is assigned last, so the badge is current when it changes.
        vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(vm.Items) && vm.Items.Count == 2 && vm.IsRunning) two.TrySetResult(); };

        queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "h1", 0, false));
        queue.Start(new TranslationJobRequest("m2", "Ep2", "t1", MakeCues(2), "h2", 0, false));
        await two.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.True(vm.IsVisible);
        Assert.Equal("翻译中 1", vm.BadgeText);
        Assert.Equal(2, vm.Items.Count);
    }

    [Fact]
    public async Task Row_status_texts()
    {
        var transport = new FakeChatTransport();
        transport.EnqueueHang();
        transport.EnqueueHang();
        using var queue = CreateQueue(transport);
        using var vm = new TranslationTasksViewModel(queue, new ImmediateDispatcher());

        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, _) =>
        {
            if (vm.Items.Count == 2 && vm.Items[0].StatusText.StartsWith("翻译中 · ", StringComparison.Ordinal))
                ready.TrySetResult();
        };

        queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "h1", 0, false));
        queue.Start(new TranslationJobRequest("m2", "Ep2", "t1", MakeCues(2), "h2", 0, false));
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal("翻译中 · 0%", vm.Items[0].StatusText);
        Assert.Equal("排队中", vm.Items[1].StatusText);
    }

    [Fact]
    public async Task Waiting_job_changes_badge_and_row()
    {
        var settings = new MemorySettings();
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        var store = new MemoryTranslationStore();
        var network = new FakeNetworkStatus(NetworkConnection.None);
        using var queue = new TranslationQueue(new FakeChatTransport(), store, () => null, settings, secrets, new ManualDelay(), new FixedClock(), new RecordingLog(), () => 0.5, network: network);
        using var vm = new TranslationTasksViewModel(queue, new ImmediateDispatcher());

        var key = queue.CurrentCacheKey("h1", "")!;
        var rev = store.CreateBuilding("h1", "fp", key, null, 2, DateTimeOffset.UnixEpoch, null);
        store.SaveResults(rev.Id, [new CueResult(0, "一", [])]);

        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, _) =>
        {
            if (vm.BadgeText == "等待网络")
                ready.TrySetResult();
        };

        queue.Start(new TranslationJobRequest("m1", "Ep1", "t1", MakeCues(2), "h1", 0, false));
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal("等待网络", vm.BadgeText);
        Assert.False(vm.IsRunning);
        Assert.Equal("等待网络 · 50%", Assert.Single(vm.Items).StatusText);
    }

    [Fact]
    public async Task Uses_the_supplied_video_name()
    {
        var transport = new FakeChatTransport();
        transport.EnqueueHang();
        using var queue = CreateQueue(transport);
        using var vm = new TranslationTasksViewModel(queue, new ImmediateDispatcher(), job => $"{job.Title} 第 1 季 第 3 集");

        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, _) => { if (vm.Items.Count == 1) ready.TrySetResult(); };

        var req = new TranslationJobRequest("m1", "最后的守灯人", "t1", MakeCues(2), "h1", 0, false);
        queue.Start(req);
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal("最后的守灯人 第 1 季 第 3 集", Assert.Single(vm.Items).Title);
        await queue.StopAndWaitAsync(req.Key, TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }
}
