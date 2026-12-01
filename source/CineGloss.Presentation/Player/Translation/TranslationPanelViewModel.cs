using System.Globalization;
using CineGloss.Core.SeriesContext;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Batching;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Export;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Text;
using CineGloss.Presentation.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Player.Translation;

public enum MainActionKind { Start, Continue, Stop, RetryFailed, Translated }

public enum BatchFilter { All, Active, Failed, Done }

public enum SegmentKind { Done, Active, Failed }

public enum ControlDot { None, Running, Done, Failed }

public sealed record ProgressSegment(double Start, double Width, SegmentKind Kind);

public sealed record BatchRowItem(
    string Label,
    string StateText,
    string StateStyle,
    string RangeText,
    string MetaText,
    bool IsCurrent,
    string DetailText,
    IReadOnlyList<string> Preview,
    IReadOnlyList<string> FailureLines,
    bool CanRetry)
{
    /// <summary>Small line under the range (UX-TRN-08).</summary>
    public string SubText { get; init; } = "";

    /// <summary>Received share while a request is in flight; null otherwise.</summary>
    public double? Progress { get; init; }

    /// <summary>The step chips shown when the row is expanded (UX-TRN-09).</summary>
    public IReadOnlyList<BatchStep> Steps { get; init; } = [];
}

/// <summary>One of the four numbers on the summary card (UX-TRN-06 ④).</summary>
public sealed record StatTile(string Label, string Value);

public sealed record QueueRowItem(
    string MediaId,
    string Title,
    string StatusText,
    double Progress,
    bool IsCurrentVideo);

public sealed partial class TranslationPanelViewModel : ObservableObject, IDisposable
{
    private readonly string mediaId;
    private readonly TranslationQueue queue;
    private readonly PlayerTranslations translations;
    private readonly Func<bool, TranslationJobRequest?> createRequest;
    private readonly IUiDispatcher dispatcher;
    private BatchFilter filter = BatchFilter.All;
    private int? currentCue;
    private bool disposed;

    [ObservableProperty] public partial MainActionKind MainAction { get; private set; } = MainActionKind.Start;
    [ObservableProperty] public partial string MainButtonText { get; private set; } = "开始翻译";
    [ObservableProperty] public partial bool IsMainEnabled { get; private set; }
    [ObservableProperty] public partial bool ShowNotConfigured { get; private set; }
    [ObservableProperty] public partial string? ConfigurationErrorText { get; private set; }
    [ObservableProperty] public partial string Title { get; private set; } = "未翻译";
    [ObservableProperty] public partial string Description { get; private set; } = "点“开始翻译”后，从当前播放位置开始翻译";
    [ObservableProperty] public partial string ProgressText { get; private set; } = "0 / 0 条 · 0%";
    [ObservableProperty] public partial IReadOnlyList<string> Stats { get; private set; } = [];
    [ObservableProperty] public partial IReadOnlyList<StatTile> StatTiles { get; private set; } = [];
    [ObservableProperty] public partial int Percent { get; private set; }
    [ObservableProperty] public partial string CountText { get; private set; } = "0 / 0 条";

    /// <summary>Dot color on the status line: run, ok, bad, warn or idle.</summary>
    [ObservableProperty] public partial string StatusStyle { get; private set; } = "idle";
    [ObservableProperty] public partial IReadOnlyList<ProgressSegment> Segments { get; private set; } = [];
    [ObservableProperty] public partial IReadOnlyList<BatchRowItem> Rows { get; private set; } = [];
    [ObservableProperty] public partial IReadOnlyList<QueueRowItem> Queue { get; private set; } = [];
    [ObservableProperty] public partial string ControlButtonText { get; private set; } = "翻译 · 0%";
    [ObservableProperty] public partial ControlDot Dot { get; private set; } = ControlDot.None;
    [ObservableProperty] public partial bool CanRetranslate { get; private set; }
    [ObservableProperty] public partial string RetranslateConfirmText { get; private set; } = "";
    [ObservableProperty] public partial string? ContextStatus { get; private set; }
    [ObservableProperty] public partial SeriesContextRecord? ContextRecord { get; private set; }
    [ObservableProperty] public partial string? ContextSourcesText { get; private set; }

    public TranslationPanelViewModel(
        string mediaId,
        TranslationQueue queue,
        PlayerTranslations translations,
        Func<bool, TranslationJobRequest?> createRequest,
        IUiDispatcher dispatcher)
    {
        this.mediaId = mediaId;
        this.queue = queue;
        this.translations = translations;
        this.createRequest = createRequest;
        this.dispatcher = dispatcher;
        queue.Changed += OnQueueChanged;
        translations.Changed += OnTranslationsChanged;
        Refresh();
    }

    public BatchFilter Filter
    {
        get => filter;
        set
        {
            if (filter == value)
                return;
            filter = value;
            OnPropertyChanged();
            Refresh();
        }
    }

    public void SetCurrentCue(int? cueIndex)
    {
        if (currentCue == cueIndex)
            return;
        currentCue = cueIndex;
        Refresh();
    }

    public TranslationJobRequest? CreateMainRequest() => MainAction is MainActionKind.Start or MainActionKind.Continue
        ? createRequest(false) : null;

    public bool NeedsSearchConsent(TranslationJobRequest request) => queue.CanSearchFor(request) && !queue.SearchConsented;

    public void Start(TranslationJobRequest request, bool? searchDecision = null)
    {
        if (searchDecision == true)
            queue.RememberSearchConsent();
        queue.Start(request with { AllowSearch = searchDecision != false && queue.SearchConsented && queue.CanSearchFor(request) });
    }

    public string? ExecuteMain()
    {
        switch (MainAction)
        {
            case MainActionKind.Start:
            case MainActionKind.Continue:
                if (CreateMainRequest() is { } req)
                    Start(req);
                return null;
            case MainActionKind.Stop:
                queue.Stop(mediaId);
                return "已停止";
            case MainActionKind.RetryFailed:
                queue.RetryFailed(mediaId);
                return null;
            default:
                return null;
        }
    }

    public TranslationJobRequest? CreateRetranslateRequest() => CanRetranslate ? createRequest(true) : null;

    [ObservableProperty] public partial bool CanExport { get; private set; }

    public ExportFile? Export(string extension)
    {
        var results = translations.Display.Results;
        if (extension is not ("srt" or "ass") || translations.Track is not { } track || !CanExport ||
            createRequest(false) is not { } request)
            return null;

        var content = extension == "srt" ? BilingualExporter.ToSrt(track.Cues, results) :
            BilingualExporter.ToAss(track.Cues, results, track.Track.Format is SubtitleFormat.Ass or SubtitleFormat.Ssa);
        return new($"{request.Title}.zh-en.{extension}", extension, content);
    }

    public void RetryBatch(string label) => queue.RetryBatch(mediaId, label);

    public void Refresh()
    {
        if (disposed)
            return;

        var snap = queue.Snapshot(mediaId);
        var display = translations.Display;
        var track = translations.Track;
        var totalCues = snap?.TotalCues ?? track?.Cues.Count ?? display.Revision?.CueCount ?? 0;
        var doneCues = snap is { State: JobState.Queued or JobState.PreparingContext or JobState.Running }
            ? snap.DoneCues
            : (display.Source is DisplaySource.CurrentReady or DisplaySource.OldConfig
                ? totalCues
                : Math.Max(display.Results.Count, snap?.DoneCues ?? 0));
        var pct = totalCues > 0 ? Math.Clamp((int)Math.Floor(doneCues * 100.0 / totalCues), 0, 100) : 0;

        var isActive = snap is { State: JobState.Queued or JobState.PreparingContext or JobState.Running };
        var isReady = display.Source is DisplaySource.CurrentReady or DisplaySource.OldConfig;
        var failedBatches = snap?.Rows.Count(r => r.State == BatchState.Failed) ?? 0;
        var configured = queue.IsConfigured;

        ShowNotConfigured = !configured;
        ConfigurationErrorText = snap?.State == JobState.ConfigurationError
            ? TranslationText.Failure(snap.ConfigurationError ?? ChatErrorKind.Unauthorized, snap.ConfigurationStatus)
            : null;

        // Main action (compute first, assign MainButtonText/IsMainEnabled before MainAction so observers of MainAction see consistent fields)
        MainActionKind nextAction;
        string nextButtonText;
        bool nextMainEnabled;
        if (isActive)
        {
            nextAction = MainActionKind.Stop;
            nextButtonText = "停止翻译";
            nextMainEnabled = true;
        }
        else if (isReady)
        {
            nextAction = MainActionKind.Translated;
            nextButtonText = "已翻译";
            nextMainEnabled = false;
        }
        else if (snap is not null && failedBatches > 0)
        {
            nextAction = MainActionKind.RetryFailed;
            nextButtonText = $"重试失败的批次（{failedBatches}）";
            nextMainEnabled = configured && track is { Cues.Count: > 0 };
        }
        else if (display.Source == DisplaySource.Partial || snap?.State == JobState.Stopped)
        {
            nextAction = MainActionKind.Continue;
            nextButtonText = $"继续翻译（已完成 {pct}%）";
            nextMainEnabled = configured && track is { Cues.Count: > 0 };
        }
        else
        {
            nextAction = MainActionKind.Start;
            nextButtonText = "开始翻译";
            nextMainEnabled = configured && track is { Cues.Count: > 0 };
        }

        // Title & description
        if (snap is { State: JobState.PreparingContext })
        {
            Title = "正在准备剧集背景…";
            Description = "正在整理剧集背景与人名术语对照表";
        }
        else if (snap is { State: JobState.Queued })
        {
            var ahead = 0;
            foreach (var active in queue.ActiveJobs)
            {
                if (string.Equals(active.MediaId, mediaId, StringComparison.Ordinal))
                    break;
                ahead++;
            }
            Title = "排队中";
            Description = $"前面还有 {ahead} 个视频";
        }
        else if (snap is { State: JobState.Running })
        {
            var requesting = snap.Rows.Count(r => r.State is BatchState.Requesting or BatchState.Retrying);
            Title = "翻译中";
            Description = $"{requesting} 批请求中 · 播放位置附近优先";
        }
        else if (snap is { State: JobState.ConfigurationError })
        {
            Title = "已停止：配置错误";
            Description = ConfigurationErrorText ?? "请检查 AI 接口配置";
        }
        else if (snap is { State: JobState.CompletedWithFailures })
        {
            Title = "已停止：有批次失败";
            Description = "未发出的批次不再发送，已完成的已存入缓存";
        }
        else if (snap is { State: JobState.Stopped })
        {
            Title = "已停止";
            Description = "未发出的批次不再发送，已完成的已存入缓存";
        }
        else if (display.Source == DisplaySource.OldConfig)
        {
            Title = "已翻译（来自旧配置：换了模型或软件更新，点“重新翻译”可按当前配置重翻）";
            Description = "全部完成，已存入缓存，断网也能看";
        }
        else if (display.Source == DisplaySource.CurrentReady)
        {
            Title = "已翻译";
            Description = "全部完成，已存入缓存，断网也能看";
        }
        else if (display.Source == DisplaySource.Partial)
        {
            Title = "部分翻译（来自缓存）";
            Description = $"已有 {display.Results.Count} 条以前翻译过；点“继续翻译”只补齐缺少的条目";
        }
        else
        {
            Title = "未翻译";
            Description = "点“开始翻译”后，从当前播放位置开始翻译";
        }

        ProgressText = $"{doneCues} / {totalCues} 条 · {pct}%";
        Percent = pct;
        CountText = $"{doneCues} / {totalCues} 条";
        StatusStyle = isActive ? "run"
            : snap is not null && failedBatches > 0 ? "bad"
            : isReady ? "ok"
            : display.Source == DisplaySource.Partial || snap?.State == JobState.Stopped ? "warn"
            : "idle";
        StatTiles = BuildStatTiles(snap);
        Segments = translations.Segments;
        Stats = BuildStats(snap);
        Rows = BuildRows(snap);
        Queue = BuildQueue();
        RefreshContext(snap);

        CanRetranslate = configured && !isActive && track is { Cues.Count: > 0 };
        CanExport = track is { Cues.Count: > 0 } && display.Results.Values.Any(result => !string.IsNullOrWhiteSpace(result.Translation));
        var fullBatches = track is { Cues.Count: > 0 } ? queue.PlanFullTrackBatchCount(track.Cues, currentCue ?? 0) : 0;
        RetranslateConfirmText = $"会重新请求全部 {fullBatches} 批，产生费用。新译文全部成功之前，继续显示现有译文；重新翻译失败时，也不会覆盖现有译文。";

        MainButtonText = nextButtonText;
        IsMainEnabled = nextMainEnabled;
        MainAction = nextAction;

        if (isActive)
        {
            ControlButtonText = $"翻译中 {pct}%";
            Dot = ControlDot.Running;
        }
        else if (snap is not null && failedBatches > 0)
        {
            ControlButtonText = isReady ? "已翻译" : $"翻译 · {pct}%";
            Dot = ControlDot.Failed;
        }
        else if (isReady)
        {
            ControlButtonText = "已翻译";
            Dot = ControlDot.Done;
        }
        else
        {
            ControlButtonText = $"翻译 · {pct}%";
            Dot = ControlDot.None;
        }
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        queue.Changed -= OnQueueChanged;
        translations.Changed -= OnTranslationsChanged;
    }

    private void OnQueueChanged(object? sender, TranslationChanged e)
    {
        if (!disposed)
            dispatcher.Post(Refresh);
    }

    private void OnTranslationsChanged(object? sender, EventArgs e)
    {
        if (!disposed)
            Refresh();
    }

    private static IReadOnlyList<string> BuildStats(JobSnapshot? snap)
    {
        if (snap is null)
            return [];

        var batchRows = snap.Rows.Where(r => r.Kind == TranslationRowKind.Batch && r.State != BatchState.Split).ToArray();
        var doneBatches = batchRows.Count(r => r.State == BatchState.Succeeded);
        var failedBatches = batchRows.Count(r => r.State == BatchState.Failed);
        var batchStat = failedBatches > 0
            ? $"批次 {doneBatches} / {batchRows.Length} 完成 · {failedBatches} 失败"
            : $"批次 {doneBatches} / {batchRows.Length} 完成";

        var elapsed = snap.Elapsed;
        var elapsedText = FormattableString.Invariant($"用时 {(int)elapsed.TotalMinutes}:{elapsed.Seconds:D2}");
        var inText = $"本次 token 输入 {FormatK(snap.InputTokens)}";
        var outText = $"输出 {FormatK(snap.OutputTokens)}（含本句释义和背景）";
        var reasoningText = snap.ReasoningTokens.HasValue
            ? $"思考 {FormatK(snap.ReasoningTokens.Value)}"
            : "思考 未提供";

        int? cacheHitTotal = snap.ContextUsage?.CacheHitTokens;
        foreach (var row in snap.Rows)
        {
            foreach (var u in row.Usage)
            {
                if (u.Usage?.CacheHitTokens is { } hit)
                    cacheHitTotal = (cacheHitTotal ?? 0) + hit;
            }
        }
        var cacheText = cacheHitTotal.HasValue
            ? $"缓存命中 {FormatK(cacheHitTotal.Value)}"
            : "缓存命中 未提供";

        return [batchStat, elapsedText, inText, outText, reasoningText, cacheText];
    }

    private static IReadOnlyList<StatTile> BuildStatTiles(JobSnapshot? snap)
    {
        if (snap is null)
            return [new("批次", "—"), new("用时", "—"), new("输入", "—"), new("输出", "—")];
        var batchRows = snap.Rows.Where(r => r.Kind == TranslationRowKind.Batch && r.State != BatchState.Split).ToArray();
        var done = batchRows.Count(r => r.State == BatchState.Succeeded);
        var elapsed = snap.Elapsed;
        return
        [
            new("批次", $"{done} / {batchRows.Length}"),
            new("用时", FormattableString.Invariant($"{(int)elapsed.TotalMinutes}:{elapsed.Seconds:D2}")),
            new("输入", FormatK(snap.InputTokens)),
            new("输出", FormatK(snap.OutputTokens))
        ];
    }

    private void RefreshContext(JobSnapshot? snap)
    {
        var series = translations.Series;
        var state = snap?.Context ?? ContextState.NotNeeded;
        var record = snap?.ContextRecord ?? translations.LockedContext;
        if (record is null && series is not null && state is ContextState.NotNeeded or ContextState.NotGenerated)
            record = queue.PreparedContext(series);

        ContextRecord = state == ContextState.Generating ? null : record;
        ContextStatus = state switch
        {
            ContextState.Generating => "生成中",
            ContextState.FailedSkipped => "失败，已跳过",
            _ when record is not null => "已生成",
            _ when series is not null => "未生成",
            _ => null
        };
        ContextSourcesText = ContextRecord is { } context
            ? "整部剧共用，每部剧只生成一次。来源：模型知识" + (context.Sources.UsedSearch
                ? $"、DeepSeek 搜索（{context.Sources.SearchResults} 条结果）" : "")
            : null;
    }

    private IReadOnlyList<BatchRowItem> BuildRows(JobSnapshot? snap)
    {
        if (snap is null || snap.Rows.Count == 0)
            return [];

        var list = new List<BatchRowItem>(snap.Rows.Count);
        foreach (var row in snap.Rows)
        {
            if (!MatchesFilter(row.State))
                continue;

            var stateText = TranslationText.BatchStateLabel(row.State, row.Attempt);
            var stateStyle = row.State switch
            {
                BatchState.Succeeded or BatchState.Cached => "ok",
                BatchState.Requesting or BatchState.Retrying => "run",
                BatchState.Failed => "bad",
                BatchState.Split => "warn",
                _ => "wait"
            };
            var rangeText = $"第 {row.FirstCue + 1}–{row.LastCue + 1} 条";
            var isCurrent = currentCue is { } c && c >= row.FirstCue && c <= row.LastCue;

            string metaText;
            string detailText;
            if (row.Kind == TranslationRowKind.Cached)
            {
                metaText = "缓存";
                detailText = "以前翻译过，直接使用缓存，不发请求。";
            }
            else
            {
                var sec = row.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture);
                metaText = row.State == BatchState.Succeeded && row.Attempt > 1
                    ? $"重试过 · {sec} 秒"
                    : (row.Elapsed > TimeSpan.Zero ? $"{sec} 秒" : "");

                var inTok = row.Usage.Sum(u => u.Usage?.PromptTokens ?? 0);
                var outTok = row.Usage.Sum(u => u.Usage?.CompletionTokens ?? 0);
                int? rTok = null;
                foreach (var u in row.Usage)
                {
                    if (u.Usage?.ReasoningTokens is { } r)
                        rTok = (rTok ?? 0) + r;
                }
                var rText = rTok.HasValue ? rTok.Value.ToString(CultureInfo.InvariantCulture) : "未提供";
                detailText = $"已收到 {row.Received} / {row.Total} 条 · token 输入 {inTok} / 输出 {outTok} · 思考 {rText} · 耗时 {sec} 秒";
            }

            var failureLines = row.Failures.Select(TranslationText.BatchFailureLine).ToArray();
            var canRetry = row.State == BatchState.Failed && queue.IsConfigured;

            list.Add(new BatchRowItem(
                $"#{row.Label}",
                stateText,
                stateStyle,
                rangeText,
                metaText,
                isCurrent,
                detailText,
                row.Preview,
                failureLines,
                canRetry)
            {
                SubText = BatchSteps.SubText(row),
                Progress = row.State == BatchState.Requesting && row.Total > 0 ? Math.Clamp((double)row.Received / row.Total, 0, 1) : null,
                Steps = BatchSteps.For(row)
            });
        }
        return list;
    }

    private bool MatchesFilter(BatchState state) => filter switch
    {
        BatchFilter.Active => state is BatchState.Waiting or BatchState.Requesting or BatchState.Retrying,
        BatchFilter.Failed => state == BatchState.Failed,
        BatchFilter.Done => state is BatchState.Succeeded or BatchState.Cached,
        _ => true
    };

    private IReadOnlyList<QueueRowItem> BuildQueue()
    {
        var active = queue.ActiveJobs;
        var list = new List<QueueRowItem>(active.Count + 1);
        var currentIncluded = false;
        foreach (var job in active)
        {
            var isCurrent = string.Equals(job.MediaId, mediaId, StringComparison.Ordinal);
            if (isCurrent)
                currentIncluded = true;
            var title = isCurrent ? $"{job.Title}（本集）" : job.Title;
            var status = job.State switch
            {
                JobState.Queued => "排队中",
                JobState.PreparingContext or JobState.Running => "进行中",
                JobState.Completed => "已完成",
                _ => "未进行"
            };
            var progress = job.TotalCues > 0 ? Math.Clamp((double)job.DoneCues / job.TotalCues, 0, 1) : 0;
            list.Add(new QueueRowItem(job.MediaId, title, status, progress, isCurrent));
        }

        if (!currentIncluded && queue.Snapshot(mediaId) is { } own)
        {
            var status = own.State == JobState.Completed ? "已完成" : "未进行";
            var progress = own.TotalCues > 0 ? Math.Clamp((double)own.DoneCues / own.TotalCues, 0, 1) : 0;
            list.Add(new QueueRowItem(own.MediaId, $"{own.Title}（本集）", status, progress, true));
        }
        return list;
    }

    private static string FormatK(int tokens) =>
        FormattableString.Invariant($"{tokens / 1000.0:0.0}k");
}
