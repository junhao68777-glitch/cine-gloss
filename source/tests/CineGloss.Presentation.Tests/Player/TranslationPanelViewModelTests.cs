using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.Playback;
using CineGloss.Core.SeriesContext;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Core.Translation.Reference;
using CineGloss.Core.Translation.Tracing;
using CineGloss.Presentation.Player.Translation;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Player;

public sealed class TranslationPanelViewModelTests
{
    private static LoadedSubtitleTrack MakeTrack(int count = 2, string hash = "h1")
    {
        var track = new SubtitleTrack("t1", "eng", "English", false, SubtitleFormat.Srt);
        var cues = Enumerable.Range(0, count)
            .Select(i => new Cue(i, TimeSpan.FromSeconds(i * 3 + 1), TimeSpan.FromSeconds(i * 3 + 3), $"Hello line {i}", null))
            .ToArray();
        return new LoadedSubtitleTrack(track, cues, hash);
    }

    private static (TranslationPanelViewModel Vm, TranslationQueue Queue, FakeChatTransport Transport, MemoryTranslationStore Store, MemorySettings Settings, MemorySecretStore Secrets, PlayerTranslations Translations) Create(
        bool configured = true,
        int cueCount = 2,
        ISeriesContextStore? contexts = null,
        ISearchProvider? search = null,
        IRequestTraceStore? traces = null)
    {
        var settings = new MemorySettings();
        var secrets = new MemorySecretStore();
        if (configured)
            secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        var transport = new FakeChatTransport();
        var store = new MemoryTranslationStore();
        var delay = new ManualDelay();
        if (contexts is not null)
            delay.HoldNext();
        var clock = new FixedClock();
        var log = new RecordingLog();
        var preparer = contexts is null ? null : new SeriesContextPreparer(transport, search ?? new ExampleSearch(), contexts, settings, delay, clock, log, traces);
        var queue = new TranslationQueue(transport, store, () => null, settings, secrets, delay, clock, log, () => 0.5, preparer, contexts, traces);
        var dispatcher = new ImmediateDispatcher();
        var translations = new PlayerTranslations("m1", queue, dispatcher, contexts is null ? null : new ExampleMedia());
        var track = MakeTrack(cueCount);
        translations.SetTrack(track);
        var vm = new TranslationPanelViewModel(
            queue, translations, retranslate => translations.CreateRequest("Sample", 0, retranslate), dispatcher, traces);
        return (vm, queue, transport, store, settings, secrets, translations);
    }

    [Fact]
    public void Export_disabled_without_results()
    {
        var (vm, queue, _, _, _, _, translations) = Create();
        using var ownedQueue = queue;
        using var ownedTranslations = translations;
        using var ownedVm = vm;
        Assert.False(vm.CanExport);
        Assert.Null(vm.Export("srt"));
    }

    [Fact]
    public void Display_only_track_shows_no_translation_needed()
    {
        var (vm, queue, _, _, _, _, translations) = Create();
        using var ownedQueue = queue;
        using var ownedTranslations = translations;
        using var ownedVm = vm;

        translations.SetTrack(null, isDisplayOnly: true);
        vm.Refresh();

        Assert.Equal("无需翻译", vm.MainButtonText);
        Assert.False(vm.IsMainEnabled);
        Assert.Equal("无需翻译", vm.ControlButtonText);
        Assert.Equal(ControlDot.None, vm.Dot);
        Assert.Equal("无需翻译", vm.Title);
        Assert.Equal("当前是中文字幕。要翻译，请在字幕菜单里换成英文字幕轨", vm.Description);
        Assert.False(vm.CanRetranslate);
        Assert.False(vm.CanExport);
    }

    [Theory]
    [InlineData("srt")]
    [InlineData("ass")]
    public void Export_file_name(string extension)
    {
        var (vm, queue, _, store, _, _, translations) = Create();
        using var ownedQueue = queue;
        using var ownedTranslations = translations;
        using var ownedVm = vm;
        var track = MakeTrack();
        var revision = store.CreateBuilding(track.SourceHash, "fp", queue.CurrentCacheKey(track.SourceHash, "")!, null, 2, DateTimeOffset.UnixEpoch, null);
        store.SaveResults(revision.Id, [new(0, "你好", [])]);
        translations.SetTrack(track);
        Assert.True(vm.CanExport);
        var file = Assert.IsType<CineGloss.Core.Translation.Export.ExportFile>(vm.Export(extension));
        Assert.Equal($"Sample.zh-en.{extension}", file.SuggestedName);
        Assert.Equal(extension, file.Extension);
        Assert.Contains("你好", file.Content);
        Assert.Contains("Hello line 1", file.Content);
        Assert.Null(vm.Export("vtt"));
    }

    [Theory]
    [InlineData(true, "已生成")]
    [InlineData(false, "失败，已跳过")]
    public async Task Context_section_states(bool valid, string terminalStatus)
    {
        var (vm, queue, transport, _, _, _, translations) = Create(contexts: new ExampleContexts());
        using var ownedQueue = queue;
        using var ownedTranslations = translations;
        using var ownedVm = vm;
        Assert.Equal("未生成", vm.ContextStatus);
        var response = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        transport.Enqueue(_ =>
        [
            new ChatStreamUpdate.Content(response.Task.GetAwaiter().GetResult()),
            new ChatStreamUpdate.Completed(ChatFinish.Stop, "stop", null)
        ]);
        transport.EnqueueHang();
        var preparing = WaitForContext(vm, "生成中");
        var terminal = WaitForContext(vm, terminalStatus);
        try
        {
            vm.ExecuteMain();
            await preparing;
        }
        finally
        {
            response.TrySetResult(valid ? """{"background":"背景","glossary":[]}""" : "{}");
        }
        await terminal;
    }

    [Theory]
    [InlineData(false, "整部剧共用，每部剧只生成一次。来源：模型知识")]
    [InlineData(true, "整部剧共用，每部剧只生成一次。来源：模型知识、DeepSeek 搜索（3 条结果）")]
    public void Context_sources_text(bool usedSearch, string expected)
    {
        var contexts = new ExampleContexts();
        contexts.Save("tv:sample", true, "背景", [new("Sample", "样例", null)], new(usedSearch, usedSearch ? 3 : 0), DateTimeOffset.UnixEpoch);
        var (vm, queue, _, _, _, _, translations) = Create(contexts: contexts);
        using var ownedQueue = queue;
        using var ownedTranslations = translations;
        using var ownedVm = vm;
        Assert.Equal("已生成", vm.ContextStatus);
        Assert.Equal(expected, vm.ContextSourcesText);
        Assert.Equal("样例", Assert.Single(vm.ContextRecord!.Glossary).Target);
    }

    private static async Task WaitForContext(TranslationPanelViewModel vm, string status)
    {
        var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Handle(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(vm.ContextStatus) && vm.ContextStatus == status)
                changed.TrySetResult();
        }
        vm.PropertyChanged += Handle;
        try
        {
            if (vm.ContextStatus != status)
                await changed.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }
        finally
        {
            vm.PropertyChanged -= Handle;
        }
    }

    private sealed class ExampleMedia : IMediaItemRepository
    {
        public MediaItem GetOrAdd(VideoIdentity identity) => throw new NotSupportedException();
        public MediaItem Find(string id) => new(id, "Sample.S01E01.mkv", 0, DateTimeOffset.UnixEpoch, "Sample")
        {
            Identification = FileNameIdentifier.Identify("Sample.S01E01.mkv")
        };
        public MediaItem? FindByPath(string path) => null;
        public IReadOnlyList<MediaItem> ListLocal(string fileName, long size) => [];
        public void MoveTo(string mediaId, string path) { }
    }

    private sealed class ExampleSearch : ISearchProvider
    {
        public Task<IReadOnlyList<SearchHit>> SearchAsync(string query, int maxResults, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<SearchHit>>([]);
    }

    private sealed class ExampleContexts : ISeriesContextStore
    {
        private SeriesContextRecord? record;
        public SeriesContextRecord? LatestReady(string seriesKey) => record is { IsReady: true } ? Latest(seriesKey) : null;
        public SeriesContextRecord? Latest(string seriesKey) => record?.SeriesKey == seriesKey ? record : null;
        public SeriesContextRecord? Find(string seriesKey, int revision) => Latest(seriesKey) is { } item && item.Revision == revision ? item : null;
        public SeriesContextRecord Save(string seriesKey, bool isReady, string background, IReadOnlyList<GlossaryEntry> glossary,
            SeriesContextSources sources, DateTimeOffset now) => record = new(seriesKey, 1, isReady, background, glossary, sources, now);
    }

    [Fact]
    public void Never_translated_shows_start()
    {
        var (vm, queue, _, _, _, _, pt) = Create();
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        Assert.Equal(MainActionKind.Start, vm.MainAction);
        Assert.Equal("开始翻译", vm.MainButtonText);
        Assert.True(vm.IsMainEnabled);
        Assert.Equal("未翻译", vm.Title);
        Assert.Equal("点“开始翻译”后，从当前播放位置开始翻译", vm.Description);
    }

    [Fact]
    public void Partial_shows_continue_with_percent()
    {
        var (vm, queue, _, store, settings, _, pt) = Create(cueCount: 4);
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        var profile = ModelProfile.TryCreate(settings.Current.Translation)!;
        var fp = CacheIdentity.Fingerprint(profile, CineGloss.Core.Lexicon.LexiconSchema.Version);
        var key = CacheIdentity.CacheKey("h1", fp, "");
        var rev = store.CreateBuilding("h1", fp, key, null, 4, DateTimeOffset.UnixEpoch, null);
        store.SaveResults(rev.Id, [new CueResult(0, "一", []), new CueResult(1, "二", [])]);
        pt.SetTrack(pt.Track);

        Assert.Equal(MainActionKind.Continue, vm.MainAction);
        Assert.Equal("继续翻译（已完成 50%）", vm.MainButtonText);
        Assert.Equal("部分翻译（来自缓存）", vm.Title);
        Assert.Equal("已有 2 条以前翻译过；点“继续翻译”只补齐缺少的条目", vm.Description);
    }

    [Fact]
    public async Task Running_shows_stop()
    {
        var (vm, queue, transport, _, _, _, pt) = Create();
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        var gate = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        transport.Enqueue(_ => [new ChatStreamUpdate.Content(gate.Task.GetAwaiter().GetResult()), new ChatStreamUpdate.Completed(ChatFinish.Stop, "stop", null)]);

        var running = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(vm.Title) && vm.Title == "翻译中")
                running.TrySetResult();
        };

        try
        {
            vm.ExecuteMain();
            await running.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

            Assert.Equal(MainActionKind.Stop, vm.MainAction);
            Assert.Equal("停止翻译", vm.MainButtonText);
            Assert.True(vm.IsMainEnabled);
            Assert.Equal("翻译中", vm.Title);
        }
        finally
        {
            gate.TrySetResult("""{"items":[{"id":0,"translation":"一","glosses":[]},{"id":1,"translation":"二","glosses":[]}]}""");
        }
    }

    [Fact]
    public async Task Failures_show_retry_count()
    {
        var (vm, queue, transport, _, _, _, pt) = Create();
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        for (var i = 0; i < 4; i++)
            transport.EnqueueError(ChatErrorKind.Network);

        var failed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, _) => { if (vm.MainAction == MainActionKind.RetryFailed) failed.TrySetResult(); };

        vm.ExecuteMain();
        await failed.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(MainActionKind.RetryFailed, vm.MainAction);
        Assert.Equal("重试失败的批次（1）", vm.MainButtonText);
        Assert.Equal("已停止：有批次失败", vm.Title);
    }

    [Fact]
    public async Task Failed_batches_show_failed_dot()
    {
        var (vm, queue, transport, _, _, _, pt) = Create();
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        for (var i = 0; i < 4; i++)
            transport.EnqueueError(ChatErrorKind.Network);

        var failed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, _) => { if (vm.Dot == ControlDot.Failed) failed.TrySetResult(); };

        vm.ExecuteMain();
        await failed.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(ControlDot.Failed, vm.Dot);
    }

    [Fact]
    public async Task Ready_shows_translated_disabled()
    {
        var (vm, queue, transport, _, _, _, pt) = Create();
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        transport.EnqueueContent("""{"items":[{"id":0,"translation":"一","glosses":[]},{"id":1,"translation":"二","glosses":[]}]}""");
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, _) => { if (vm.MainAction == MainActionKind.Translated) done.TrySetResult(); };

        vm.ExecuteMain();
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(MainActionKind.Translated, vm.MainAction);
        Assert.Equal("已翻译", vm.MainButtonText);
        Assert.False(vm.IsMainEnabled);
        Assert.Equal("已翻译", vm.Title);
    }

    [Fact]
    public void Old_config_title()
    {
        var (vm, queue, _, store, _, _, pt) = Create();
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        var rev = store.CreateBuilding("h1", "old-fp", "old-key", null, 2, DateTimeOffset.UnixEpoch, null);
        store.SaveResults(rev.Id, [new CueResult(0, "一", []), new CueResult(1, "二", [])]);
        store.Promote(rev.Id);
        pt.SetTrack(pt.Track);

        Assert.Equal("已翻译（来自旧配置：换了模型或软件更新，点“重新翻译”可按当前配置重翻）", vm.Title);
        Assert.Equal(MainActionKind.Translated, vm.MainAction);
    }

    [Theory]
    [InlineData(true, "已翻译（来自旧配置：换了参考译文，点“重新翻译”才按新参考翻译）")]
    [InlineData(false, "已翻译（来自旧配置：翻译时未带参考，想要带参考的版本，点“重新翻译”）")]
    public void Old_config_title_explains_reference_change(bool oldUsesReference, string title)
    {
        var (vm, queue, _, store, _, _, player) = Create();
        using var queueScope = queue;
        using var playerScope = player;
        using var vmScope = vm;
        var oldReference = oldUsesReference ? new RevisionReference("old", "旧参考") : null;
        var revision = store.CreateBuilding("h1", "old-fp", "old-key", null, 2, DateTimeOffset.UnixEpoch, oldReference);
        store.Promote(revision.Id);
        player.SetReference(oldUsesReference
            ? new ReferenceState.Unavailable(ReferenceSkipReason.UserDisabled)
            : new ReferenceState.Ready(new PreparedReference("zh", "简体中文", [], TimeSpan.Zero, "current")));

        Assert.Equal(title, vm.Title);
    }

    [Fact]
    public void Start_with_timing_mismatch_returns_toast()
    {
        var (vm, queue, transport, _, _, _, player) = Create();
        using var queueScope = queue;
        using var playerScope = player;
        using var vmScope = vm;
        transport.EnqueueHang();
        player.SetReference(new ReferenceState.Unavailable(ReferenceSkipReason.TimingMismatch));

        Assert.Equal("参考未使用：时间对不上，这次按原来的方式翻译", vm.ExecuteMain());
    }

    [Fact]
    public void Not_configured_disables_and_warns()
    {
        var (vm, queue, _, _, _, _, pt) = Create(configured: false);
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        Assert.True(vm.ShowNotConfigured);
        Assert.False(vm.IsMainEnabled);
    }

    [Fact]
    public async Task Config_error_banner_text()
    {
        var (vm, queue, transport, _, _, _, pt) = Create();
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        transport.EnqueueError(ChatErrorKind.ModelNotFound, 404);
        var errored = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, _) => { if (vm.ConfigurationErrorText is not null) errored.TrySetResult(); };

        vm.ExecuteMain();
        await errored.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal("已停止：配置错误", vm.Title);
        Assert.Equal("配置错误：模型不存在，请检查模型名", vm.ConfigurationErrorText);
    }

    [Fact]
    public async Task Stop_returns_toast()
    {
        var (vm, queue, transport, _, _, _, pt) = Create();
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        transport.EnqueueHang();
        var running = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, _) => { if (vm.MainAction == MainActionKind.Stop) running.TrySetResult(); };

        vm.ExecuteMain();
        await running.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal("已停止", vm.ExecuteMain());
    }

    [Fact]
    public async Task Filter_failed_only()
    {
        var (vm, queue, transport, _, _, _, pt) = Create();
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        for (var i = 0; i < 4; i++)
            transport.EnqueueError(ChatErrorKind.Network);

        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, _) => { if (vm.MainAction == MainActionKind.RetryFailed) done.TrySetResult(); };

        vm.ExecuteMain();
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        vm.Filter = BatchFilter.Failed;
        Assert.Single(vm.Rows);
        vm.Filter = BatchFilter.Done;
        Assert.Empty(vm.Rows);
    }

    [Fact]
    public async Task Retried_success_meta()
    {
        var (vm, queue, transport, _, _, _, pt) = Create();
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        transport.EnqueueError(ChatErrorKind.Network);
        transport.EnqueueContent("""{"items":[{"id":0,"translation":"一","glosses":[]},{"id":1,"translation":"二","glosses":[]}]}""",
            usage: new ChatUsage(100, 50, null, null, null));

        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, _) => { if (vm.MainAction == MainActionKind.Translated) done.TrySetResult(); };

        vm.ExecuteMain();
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var row = Assert.Single(vm.Rows);
        Assert.StartsWith("重试过 · ", row.MetaText);
    }

    [Fact]
    public async Task Reasoning_not_provided_text()
    {
        var (vm, queue, transport, _, _, _, pt) = Create();
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        transport.EnqueueContent("""{"items":[{"id":0,"translation":"一","glosses":[]},{"id":1,"translation":"二","glosses":[]}]}""",
            usage: new ChatUsage(1000, 500, null, null, null));

        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, _) => { if (vm.MainAction == MainActionKind.Translated) done.TrySetResult(); };

        vm.ExecuteMain();
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Contains("思考 未提供", vm.Stats);
        var tokensDetail = Assert.Single(vm.Rows).Details[1];
        Assert.Equal("tokens", tokensDetail.Label);
        Assert.StartsWith("输入 ", tokensDetail.Value);
    }

    [Fact]
    public async Task Current_position_row_marked()
    {
        var (vm, queue, transport, _, _, _, pt) = Create();
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        transport.EnqueueContent("""{"items":[{"id":0,"translation":"一","glosses":[]},{"id":1,"translation":"二","glosses":[]}]}""");
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, _) => { if (vm.MainAction == MainActionKind.Translated) done.TrySetResult(); };

        vm.ExecuteMain();
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        vm.SetCurrentCue(1);
        Assert.True(Assert.Single(vm.Rows).IsCurrent);
    }

    [Fact]
    public void Retranslate_confirm_counts_full_track_batches()
    {
        var (vm, queue, _, _, _, _, pt) = Create(cueCount: 200);
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        // FirstBatchSize=40, BatchSize=150 -> 40 + 150 + 10 = 3 batches
        Assert.Contains("的全部 3 批", vm.RetranslateConfirmText);
    }

    [Fact]
    public void Retranslate_confirm_counts_batches_from_current_cue()
    {
        var (vm, queue, _, _, _, _, pt) = Create(cueCount: 20);
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        Assert.Contains("的全部 1 批", vm.RetranslateConfirmText);
        vm.SetCurrentCue(10);
        Assert.Contains("的全部 2 批", vm.RetranslateConfirmText);
    }

    [Fact]
    public void Retranslate_confirm_names_track()
    {
        var (vm, queue, _, _, _, _, pt) = Create();
        using var ownedQueue = queue;
        using var ownedTranslations = pt;
        using var ownedPanel = vm;
        Assert.StartsWith("会重新请求‘English’的全部 1 批", vm.RetranslateConfirmText);

        var other = MakeTrack();
        pt.SetTrack(other with { Track = other.Track with { Id = "t2", Title = "SDH" } });
        Assert.StartsWith("会重新请求‘SDH’的全部 1 批", vm.RetranslateConfirmText);
    }

    [Fact]
    public void Queued_track_counts_other_tracks_as_tasks()
    {
        var (vm, queue, transport, _, _, _, pt) = Create();
        using var ownedQueue = queue;
        using var ownedTranslations = pt;
        using var ownedPanel = vm;
        transport.EnqueueHang();
        vm.ExecuteMain();
        var other = MakeTrack(hash: "h2");
        pt.SetTrack(other with { Track = other.Track with { Id = "t2" } });
        vm.ExecuteMain();
        Assert.Equal("排队中", vm.Title);
        Assert.Equal("前面还有 1 个翻译任务", vm.Description);
    }

    [Fact]
    public async Task Control_button_text_and_dot()
    {
        var (vm, queue, transport, _, _, _, pt) = Create();
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        Assert.Equal("翻译 · 0%", vm.ControlButtonText);
        Assert.Equal(ControlDot.None, vm.Dot);

        var gate = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        transport.Enqueue(_ => [new ChatStreamUpdate.Content(gate.Task.GetAwaiter().GetResult()), new ChatStreamUpdate.Completed(ChatFinish.Stop, "stop", null)]);

        var running = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, _) => { if (vm.Dot == ControlDot.Running) running.TrySetResult(); };
        vm.ExecuteMain();
        await running.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.StartsWith("翻译中 ", vm.ControlButtonText);

        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, _) => { if (vm.Dot == ControlDot.Done) done.TrySetResult(); };
        gate.SetResult("""{"items":[{"id":0,"translation":"一","glosses":[]},{"id":1,"translation":"二","glosses":[]}]}""");
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal("已翻译", vm.ControlButtonText);
        Assert.Equal(ControlDot.Done, vm.Dot);
    }

    [Fact]
    public async Task Run_row_links_its_traces()
    {
        var traces = new MemoryRequestTraceStore();
        var (vm, queue, transport, _, _, _, pt) = Create(traces: traces);
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        transport.EnqueueContent("""{"items":[{"id":0,"translation":"一","glosses":[]}]}""");
        transport.EnqueueContent("""{"items":[{"id":1,"translation":"二","glosses":[]}]}""");
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, _) => { if (vm.MainAction == MainActionKind.Translated) done.TrySetResult(); };

        vm.ExecuteMain();
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var link = Assert.Single(Assert.Single(vm.Rows).TraceLinks);
        Assert.Equal("查看请求与回复", link.Text);
        Assert.Equal([1L, 2L], link.AttemptIds);

        var (vmNoTrace, queue2, transport2, _, _, _, pt2) = Create();
        using var _4 = vmNoTrace;
        using var _5 = pt2;
        using var _6 = queue2;
        transport2.EnqueueContent("""{"items":[{"id":0,"translation":"一","glosses":[]},{"id":1,"translation":"二","glosses":[]}]}""");
        var done2 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vmNoTrace.PropertyChanged += (_, _) => { if (vmNoTrace.MainAction == MainActionKind.Translated) done2.TrySetResult(); };
        vmNoTrace.ExecuteMain();
        await done2.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Empty(Assert.Single(vmNoTrace.Rows).TraceLinks);
    }

    [Fact]
    public void Cached_row_lists_recorded_batches()
    {
        var traces = new MemoryRequestTraceStore();
        var (vm, queue, _, store, _, _, pt) = Create(cueCount: 80, traces: traces);
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        var key = queue.CurrentCacheKey("h1", "")!;
        var rev = store.CreateBuilding("h1", "fp", key, null, 80, DateTimeOffset.UtcNow, null);
        store.SaveResults(rev.Id, Enumerable.Range(0, 80).Select(i => new CueResult(i, $"译{i}", [])).ToArray());
        store.Promote(rev.Id);
        traces.Groups.Add((rev.Id, new TraceBatchGroup("1", 0, 39, [1L, 2L])));
        traces.Groups.Add((rev.Id, new TraceBatchGroup("2", 40, 79, [3L])));

        pt.Reload();
        var callsAfterFirst = traces.RecordedBatchesCalls;
        pt.Reload();

        var row = Assert.Single(vm.Rows);
        Assert.Equal(["#1 第 1–40 条 · 查看请求与回复", "#2 第 41–80 条 · 查看请求与回复"], row.TraceLinks.Select(l => l.Text));
        Assert.Equal([1L, 2L], row.TraceLinks[0].AttemptIds);
        Assert.Equal([3L], row.TraceLinks[1].AttemptIds);
        Assert.Equal(1, callsAfterFirst);
        Assert.Equal(1, traces.RecordedBatchesCalls);
    }

    [Fact]
    public void Ready_episode_without_job_shows_cached_row()
    {
        var (vm, queue, _, store, _, _, pt) = Create(cueCount: 120);
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        Assert.Empty(vm.Rows);

        var key = queue.CurrentCacheKey("h1", "")!;
        var rev = store.CreateBuilding("h1", "fp", key, null, 120, DateTimeOffset.UtcNow, null);
        store.SaveResults(rev.Id, Enumerable.Range(0, 120).Select(i => new CueResult(i, $"译{i}", [])).ToArray());
        store.Promote(rev.Id);
        pt.Reload();

        var row = Assert.Single(vm.Rows);
        Assert.Equal("缓存", row.StateText);
        Assert.Equal("第 1–120 条", row.RangeText);
        Assert.Empty(row.TraceLinks);
    }

    [Fact]
    public void Context_trace_id_follows_latest_series_record()
    {
        var traces = new MemoryRequestTraceStore();
        var contexts = new ExampleContexts();
        contexts.Save("tv:sample", true, "bg", [new("a", "b", null)], new(false, 0), DateTimeOffset.UtcNow);
        traces.SeriesLatest["tv:sample"] = 9;

        var (vm, queue, _, _, _, _, pt) = Create(contexts: contexts, traces: traces);
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        vm.RefreshContextTrace();
        Assert.Equal(9L, vm.ContextTraceId);
    }

    [Fact]
    public async Task Waiting_for_network_shows_amber_status()
    {
        var settings = new MemorySettings();
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        var transport = new FakeChatTransport();
        var store = new MemoryTranslationStore();
        var network = new FakeNetworkStatus(NetworkConnection.None);
        using var queue = new TranslationQueue(transport, store, () => null, settings, secrets, new ManualDelay(), new FixedClock(), new RecordingLog(), () => 0.5, network: network);
        var dispatcher = new ImmediateDispatcher();
        using var pt = new PlayerTranslations("m1", queue, dispatcher);
        var track = MakeTrack(2);
        var key = queue.CurrentCacheKey(track.SourceHash, "")!;
        var rev = store.CreateBuilding(track.SourceHash, "fp", key, null, 2, DateTimeOffset.UnixEpoch, null);
        store.SaveResults(rev.Id, [new CueResult(0, "一", [])]);
        pt.SetTrack(track);
        using var vm = new TranslationPanelViewModel(queue, pt, retranslate => pt.CreateRequest("Sample", 0, retranslate), dispatcher);

        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, _) => { if (vm.Dot == ControlDot.Waiting) waiting.TrySetResult(); };

        vm.ExecuteMain();
        await waiting.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal("等待网络", vm.Title);
        Assert.Equal("没有网络，翻译已暂停，恢复后自动继续", vm.Description);
        Assert.Equal("等待网络 50%", vm.ControlButtonText);
        Assert.Equal(ControlDot.Waiting, vm.Dot);
        Assert.Equal("warn", vm.StatusStyle);
        Assert.Equal("停止翻译", vm.MainButtonText);
    }

    [Fact]
    public async Task Wifi_wait_uses_mobile_data_description()
    {
        var settings = new MemorySettings();
        settings.Update(s => s with { Translation = s.Translation with { WifiOnly = true } });
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        var transport = new FakeChatTransport();
        var store = new MemoryTranslationStore();
        var network = new FakeNetworkStatus(NetworkConnection.Cellular);
        using var queue = new TranslationQueue(transport, store, () => null, settings, secrets, new ManualDelay(), new FixedClock(), new RecordingLog(), () => 0.5, network: network);
        var dispatcher = new ImmediateDispatcher();
        using var pt = new PlayerTranslations("m1", queue, dispatcher);
        pt.SetTrack(MakeTrack(2));
        using var vm = new TranslationPanelViewModel(queue, pt, retranslate => pt.CreateRequest("Sample", 0, retranslate), dispatcher);

        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, _) => { if (vm.Title == "等待 Wi-Fi") waiting.TrySetResult(); };

        vm.ExecuteMain();
        await waiting.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal("等待 Wi-Fi", vm.Title);
        Assert.Equal("正在使用移动数据，翻译已暂停，连上 Wi-Fi 后自动继续", vm.Description);
        Assert.Equal("等待 Wi-Fi 0%", vm.ControlButtonText);
        Assert.Equal(ControlDot.Waiting, vm.Dot);
    }

    [Theory]
    [InlineData(NetworkConnection.None, false, "等待网络")]
    [InlineData(NetworkConnection.Cellular, true, "等待 Wi-Fi")]
    public async Task Queue_row_shows_network_wait(NetworkConnection connection, bool wifiOnly, string expectedStatus)
    {
        var settings = new MemorySettings();
        settings.Update(s => s with { Translation = s.Translation with { WifiOnly = wifiOnly } });
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        var transport = new FakeChatTransport();
        var store = new MemoryTranslationStore();
        var network = new FakeNetworkStatus(connection);
        using var queue = new TranslationQueue(transport, store, () => null, settings, secrets, new ManualDelay(), new FixedClock(), new RecordingLog(), () => 0.5, network: network);
        var dispatcher = new ImmediateDispatcher();
        using var pt = new PlayerTranslations("m1", queue, dispatcher);
        pt.SetTrack(MakeTrack(2));
        using var vm = new TranslationPanelViewModel(queue, pt, retranslate => pt.CreateRequest("Sample", 0, retranslate), dispatcher);

        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, _) =>
        {
            if (vm.Queue.Any(q => q.StatusText == expectedStatus))
                waiting.TrySetResult();
        };

        vm.ExecuteMain();
        await waiting.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(expectedStatus, Assert.Single(vm.Queue).StatusText);
    }

    [Fact]
    public async Task Stopped_retranslation_can_continue()
    {
        var (vm, queue, transport, store, settings, _, pt) = Create(cueCount: 4);
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;
        settings.Update(s => s with { Translation = s.Translation with { FirstBatchSize = 2, BatchSize = 2 } });

        var readyKey = queue.CurrentCacheKey("h1", "")!;
        var ready = store.CreateBuilding("h1", "fp", readyKey, null, 4, DateTimeOffset.UnixEpoch, null);
        store.SaveResults(ready.Id, Enumerable.Range(0, 4).Select(i => new CueResult(i, $"旧{i}", [])).ToArray());
        store.Promote(ready.Id);
        pt.SetTrack(pt.Track);

        var secondStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSecond = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        transport.EnqueueContent("""{"items":[{"id":0,"translation":"新0","glosses":[]},{"id":1,"translation":"新1","glosses":[]}]}""");
        transport.Enqueue(_ =>
        {
            secondStarted.TrySetResult();
            return [new ChatStreamUpdate.Content(releaseSecond.Task.GetAwaiter().GetResult()), new ChatStreamUpdate.Completed(ChatFinish.Stop, "stop", null)];
        });

        var reRequest = vm.CreateRetranslateRequest()!;
        Assert.True(reRequest.Retranslate);
        vm.Start(reRequest);
        await secondStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        queue.Stop(reRequest.Key);
        releaseSecond.TrySetResult("""{"items":[{"id":2,"translation":"新2","glosses":[]},{"id":3,"translation":"新3","glosses":[]}]}""");
        await queue.StopAndWaitAsync(reRequest.Key, TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        vm.Refresh();

        Assert.Equal(MainActionKind.ContinueRetranslate, vm.MainAction);
        Assert.Equal("继续重新翻译", vm.MainButtonText);
        Assert.True(vm.IsMainEnabled);
        Assert.Equal("已翻译", vm.ControlButtonText);
        Assert.True(vm.CreateMainRequest()!.Retranslate);
    }

    [Fact]
    public async Task Rebuilt_view_model_and_queue_can_continue_retranslation()
    {
        var settings = new MemorySettings();
        settings.Update(s => s with { Translation = s.Translation with { FirstBatchSize = 2, BatchSize = 2 } });
        var secrets = new MemorySecretStore();
        secrets.Write(TranslationSecrets.ApiKey, "sk-test");
        var store = new MemoryTranslationStore();
        var dispatcher = new ImmediateDispatcher();

        using (var firstQueue = new TranslationQueue(new FakeChatTransport(), store, () => null, settings, secrets, new ManualDelay(), new FixedClock(), new RecordingLog(), () => 0.5))
        {
            var cacheKey = firstQueue.CurrentCacheKey("h1", "")!;
            var ready = store.CreateBuilding("h1", "fp", cacheKey, null, 4, DateTimeOffset.UnixEpoch, null);
            store.SaveResults(ready.Id, Enumerable.Range(0, 4).Select(i => new CueResult(i, $"旧{i}", [])).ToArray());
            store.Promote(ready.Id);

            var building = store.CreateBuilding("h1", "fp", cacheKey, null, 4, DateTimeOffset.UnixEpoch, null);
            store.SaveResults(building.Id, [new CueResult(0, "新0", []), new CueResult(1, "新1", [])]);
        }

        var transport = new FakeChatTransport();
        transport.EnqueueContent("""{"items":[{"id":2,"translation":"新2","glosses":[]},{"id":3,"translation":"新3","glosses":[]}]}""");
        using var queue = new TranslationQueue(transport, store, () => null, settings, secrets, new ManualDelay(), new FixedClock(), new RecordingLog(), () => 0.5);
        using var pt = new PlayerTranslations("m1", queue, dispatcher);
        pt.SetTrack(MakeTrack(4));
        using var vm = new TranslationPanelViewModel(queue, pt, retranslate => pt.CreateRequest("Sample", 0, retranslate), dispatcher);

        Assert.Equal(MainActionKind.ContinueRetranslate, vm.MainAction);
        Assert.Equal("继续重新翻译", vm.MainButtonText);
        Assert.True(vm.IsMainEnabled);
        Assert.Equal("已翻译", vm.ControlButtonText);
        Assert.True(vm.CreateMainRequest()!.Retranslate);

        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, _) => { if (vm.MainAction == MainActionKind.Translated) done.TrySetResult(); };

        vm.ExecuteMain();
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var sent = Assert.Single(transport.Requests);
        using var doc = System.Text.Json.JsonDocument.Parse(sent.UserContent);
        var ids = doc.RootElement.GetProperty("items").EnumerateArray()
            .Select(el => el.GetProperty("id").GetInt32()).ToArray();
        Assert.Equal([2, 3], ids);
    }

    [Fact]
    public async Task Retranslation_with_failed_batches_offers_retry()
    {
        var (vm, queue, transport, store, _, _, pt) = Create(cueCount: 2);
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        var cacheKey = queue.CurrentCacheKey("h1", "")!;
        var ready = store.CreateBuilding("h1", "fp", cacheKey, null, 2, DateTimeOffset.UnixEpoch, null);
        store.SaveResults(ready.Id, [new CueResult(0, "旧0", []), new CueResult(1, "旧1", [])]);
        store.Promote(ready.Id);
        pt.SetTrack(pt.Track);

        for (var i = 0; i < 4; i++)
            transport.EnqueueError(ChatErrorKind.Network);

        var failed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PropertyChanged += (_, _) => { if (vm.MainAction == MainActionKind.RetryFailed) failed.TrySetResult(); };

        vm.Start(vm.CreateRetranslateRequest()!);
        await failed.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(MainActionKind.RetryFailed, vm.MainAction);
        Assert.Equal("重试失败的批次（1）", vm.MainButtonText);
        Assert.Equal("已翻译", vm.ControlButtonText);
    }

    [Fact]
    public void Finished_translation_without_unfinished_revision_stays_translated()
    {
        var (vm, queue, _, store, _, _, pt) = Create(cueCount: 2);
        using var _1 = vm;
        using var _2 = pt;
        using var _3 = queue;

        var cacheKey = queue.CurrentCacheKey("h1", "")!;
        var ready = store.CreateBuilding("h1", "fp", cacheKey, null, 2, DateTimeOffset.UnixEpoch, null);
        store.SaveResults(ready.Id, [new CueResult(0, "译0", []), new CueResult(1, "译1", [])]);
        store.Promote(ready.Id);
        pt.SetTrack(pt.Track);

        Assert.Equal(MainActionKind.Translated, vm.MainAction);
        Assert.Equal("已翻译", vm.MainButtonText);
        Assert.False(vm.IsMainEnabled);
        Assert.Equal("已翻译", vm.ControlButtonText);
    }
}
