using System.Globalization;
using System.Text;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Tracing;
using CineGloss.Presentation.Text;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Player.Translation.Trace;

public sealed partial class RequestTraceViewModel(IRequestTraceStore store) : ObservableObject
{
    private const int DefaultVisibleCueRows = 16;

    private IReadOnlyList<long> attemptIds = [];
    private IReadOnlyList<TraceRecord> records = [];
    private IReadOnlyList<CueRow> allItemRows = [];
    private bool showAllRows;

    [ObservableProperty] public partial string? LoadError { get; private set; }
    [ObservableProperty] public partial bool IsSeries { get; private set; }

    [ObservableProperty] public partial string HeaderTitle { get; private set; } = "";
    [ObservableProperty] public partial string StatusText { get; private set; } = "";
    [ObservableProperty] public partial string StatusStyle { get; private set; } = "wait";
    [ObservableProperty] public partial string HeaderLine { get; private set; } = "";
    [ObservableProperty] public partial IReadOnlyList<AttemptItem> Attempts { get; private set; } = [];
    [ObservableProperty] public partial int SelectedAttempt { get; set; }

    [ObservableProperty] public partial TraceTab Tab { get; set; } = TraceTab.Process;
    [ObservableProperty] public partial string TabHint { get; private set; } = "";
    [ObservableProperty] public partial string CompareTabLabel { get; private set; } = "原文与译文";

    [ObservableProperty] public partial IReadOnlyList<TraceStat> Stats { get; private set; } = [];
    [ObservableProperty] public partial IReadOnlyList<TraceStep> Steps { get; private set; } = [];
    [ObservableProperty] public partial ArrivalChart? Arrivals { get; private set; }
    [ObservableProperty] public partial IReadOnlyList<CompositionSlice> Composition { get; private set; } = [];
    [ObservableProperty] public partial string CompositionTotal { get; private set; } = "";
    [ObservableProperty] public partial string CompositionNote { get; private set; } = "";
    [ObservableProperty] public partial IReadOnlyList<UsageRow> Usage { get; private set; } = [];
    [ObservableProperty] public partial string UsageNote { get; private set; } = "";

    [ObservableProperty] public partial IReadOnlyList<RequestPart> RequestParts { get; private set; } = [];
    [ObservableProperty] public partial TracePartKey? OpenPart { get; set; }
    [ObservableProperty] public partial string SystemPrompt { get; private set; } = "";
    [ObservableProperty] public partial string? Background { get; private set; }
    [ObservableProperty] public partial IReadOnlyList<GlossaryEntry> Glossary { get; private set; } = [];
    [ObservableProperty] public partial IReadOnlyList<ParamRow> Params { get; private set; } = [];

    [ObservableProperty] public partial CueFilter Filter { get; set; } = CueFilter.All;
    [ObservableProperty] public partial string AttentionLabel { get; private set; } = "需要注意 0";
    public bool HasReference => CurrentRecord?.Reference is not null;
    public IReadOnlyList<(string Rid, string Text)> ReferenceLines => CurrentRecord?.Reference?.Lines
        .Select(line => (FormattableString.Invariant($"rid {line.Rid}"), line.Text)).ToArray() ?? [];
    public const string ReferencePartNote = "按本批第一条开始前 5 秒到最后一条结束后 5 秒取出，时间已按整体偏移校正；参考可能是繁体或含港台用词，输出一律用简体和大陆用法。";
    public const string ReferenceTableNote = "对应的官方句是本地按时间重叠算出的提示，模型可以不按它来。";
    public string OfficialLabel => SourceFilterLabel("沿用官方", "official");
    public string OwnLabel => SourceFilterLabel("自己翻", "own");
    public string UnmarkedLabel => SourceFilterLabel("未标注", "unk");
    [ObservableProperty] public partial IReadOnlyList<CueRow> BeforeRows { get; private set; } = [];
    [ObservableProperty] public partial IReadOnlyList<CueRow> AfterRows { get; private set; } = [];
    [ObservableProperty] public partial bool BeforeOpen { get; set; }
    [ObservableProperty] public partial bool AfterOpen { get; set; }
    [ObservableProperty] public partial string BeforeLabel { get; private set; } = "";
    [ObservableProperty] public partial string AfterLabel { get; private set; } = "";
    [ObservableProperty] public partial string ItemsGroupLabel { get; private set; } = "";
    [ObservableProperty] public partial IReadOnlyList<CueRow> VisibleRows { get; private set; } = [];
    [ObservableProperty] public partial int HiddenCount { get; private set; }

    [ObservableProperty] public partial SeriesResultView? SeriesResult { get; private set; }

    [ObservableProperty] public partial bool ExpandUser { get; set; } = true;
    [ObservableProperty] public partial bool ShowStream { get; set; }
    [ObservableProperty] public partial IReadOnlyList<CodeLine> RequestLines { get; private set; } = [];
    [ObservableProperty] public partial string RequestSize { get; private set; } = "";
    [ObservableProperty] public partial IReadOnlyList<CodeLine> ResponseLines { get; private set; } = [];
    [ObservableProperty] public partial string ResponseLabel { get; private set; } = "";

    [ObservableProperty] public partial string? FilePath { get; private set; }
    [ObservableProperty] public partial string FilePathShort { get; private set; } = "";

    public async Task LoadAsync(TraceTarget target, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(target);
        LoadError = null;

        if (target.AttemptIds.Count == 0)
        {
            LoadError = "这次请求的记录读不到，可能已被删除。";
            return;
        }

        var loaded = new List<TraceRecord>(target.AttemptIds.Count);
        foreach (var id in target.AttemptIds)
        {
            var rec = await store.ReadAsync(id, ct);
            if (rec is null)
            {
                LoadError = "这次请求的记录读不到，可能已被删除。";
                return;
            }
            loaded.Add(rec);
        }

        attemptIds = target.AttemptIds;
        records = loaded;
        IsSeries = records[0].Kind == TraceKind.Series;
        CompareTabLabel = IsSeries ? "生成结果" : "原文与译文";
        Tab = TraceTab.Process;
        UpdateTabHint();

        BuildHeader();
        BuildAttempts();

        var lastIndex = records.Count - 1;
        if (SelectedAttempt != lastIndex)
            SelectedAttempt = lastIndex;
        else
            ApplySelectedAttempt();
    }

    public void ShowAll()
    {
        showAllRows = true;
        UpdateVisibleRows();
    }

    public void SelectPart(TracePartKey key)
    {
        switch (key)
        {
            case TracePartKey.System:
            case TracePartKey.Background:
            case TracePartKey.Glossary:
            case TracePartKey.Reference:
                Tab = TraceTab.Compare;
                OpenPart = key;
                break;
            case TracePartKey.Before:
                Tab = TraceTab.Compare;
                BeforeOpen = true;
                break;
            case TracePartKey.After:
                Tab = TraceTab.Compare;
                AfterOpen = true;
                break;
            case TracePartKey.Items:
            case TracePartKey.SeriesInput:
                Tab = TraceTab.Compare;
                break;
            case TracePartKey.Json:
                Tab = TraceTab.Raw;
                break;
        }
    }

    public string CopyRequest() =>
        CurrentRecord is { } rec ? RawText.CopyRequest(rec) : "";

    public string CopyResponse() =>
        CurrentRecord is { } rec ? RawText.CopyResponse(rec, ShowStream) : "";

    private TraceRecord? CurrentRecord =>
        SelectedAttempt >= 0 && SelectedAttempt < records.Count ? records[SelectedAttempt] : null;

    partial void OnSelectedAttemptChanged(int value)
    {
        if (records.Count == 0)
            return;
        ApplySelectedAttempt();
    }

    partial void OnTabChanged(TraceTab value) => UpdateTabHint();

    partial void OnFilterChanged(CueFilter value) => UpdateVisibleRows();

    partial void OnExpandUserChanged(bool value) => UpdateRawRequest();

    partial void OnShowStreamChanged(bool value) => UpdateRawResponse();

    private void UpdateTabHint()
    {
        TabHint = Tab switch
        {
            TraceTab.Process => "用平常的话说明这一批从发出到写入的每一步",
            TraceTab.Compare => IsSeries
                ? "这次生成的剧情背景、人名术语对照表和联网搜索的摘要"
                : "模型实际看到的原文和它的回答，逐条对照校验结果",
            TraceTab.Raw => "和服务之间真实往来的数据，Key 已去掉",
            _ => ""
        };
    }

    private void BuildHeader()
    {
        var first = records[0];
        var last = records[^1];

        if (IsSeries)
        {
            var title = first.Series?.Title ?? "";
            HeaderTitle = $"剧集背景 · {title}";
            var localTime = first.SentUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            var sources = new List<string>();
            if (first.Series?.UsedTmdb == true)
                sources.Add("TMDB 资料");
            sources.Add("模型知识");
            if (first.Series is { Searches.Count: > 0 })
                sources.Add("联网搜索");
            HeaderLine = $"生成时间 {localTime} · 来源：{string.Join("、", sources)}";
        }
        else
        {
            var firstNum = (first.FirstCue ?? 0) + 1;
            var lastNum = (first.LastCue ?? 0) + 1;
            HeaderTitle = string.Create(CultureInfo.InvariantCulture, $"第 {first.BatchLabel} 批 · 第 {firstNum}–{lastNum} 条");

            var parts = new List<string>();
            if (first.Video is { } video)
            {
                var videoText = video.Season.HasValue && video.Episode.HasValue
                    ? string.Create(CultureInfo.InvariantCulture, $"{video.Title} 第 {video.Season} 季第 {video.Episode} 集")
                    : video.Title;
                if (!string.IsNullOrEmpty(videoText))
                    parts.Add(videoText);
            }
            if (first.Origin is { } origin)
            {
                var originText = TranslationText.Origin(origin, first.SplitFrom);
                if (!string.IsNullOrEmpty(originText))
                    parts.Add(originText);
            }
            if (CurrentRecord?.Reference is { } reference)
                parts.Add($"参考：{reference.TrackLabel}");
            parts.Add(first.SentUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            HeaderLine = string.Join(" · ", parts);
        }

        (StatusText, StatusStyle) = last.Result.Outcome switch
        {
            TraceOutcome.Succeeded => (records.Count > 1 ? "成功 · 重试过" : "成功", "ok"),
            TraceOutcome.Failed => ("失败", "bad"),
            TraceOutcome.Split => ("已拆分", "warn"),
            TraceOutcome.Cancelled => ("已取消", "wait"),
            _ => ("进行中", "run")
        };
    }

    private void BuildAttempts()
    {
        var list = new List<AttemptItem>(records.Count);
        foreach (var rec in records)
        {
            var label = rec.IsRepair
                ? string.Create(CultureInfo.InvariantCulture, $"第 {rec.Attempt} 次 · 修补")
                : string.Create(CultureInfo.InvariantCulture, $"第 {rec.Attempt} 次");

            var dotStyle = rec.Result.Outcome switch
            {
                TraceOutcome.Succeeded => rec.Result.Cues.All(c => c.Outcome == CueOutcome.Accepted && c.Dropped.Count == 0) ? "ok" : "warn",
                TraceOutcome.RepairNext or TraceOutcome.RetryNext or TraceOutcome.Split => "warn",
                _ => "bad"
            };

            string summary;
            if (IsSeries)
            {
                summary = "";
            }
            else
            {
                var total = rec.Estimate?.CueCount ?? rec.Result.Cues.Count;
                var ok = rec.Result.Cues.Count(c => c.Outcome is CueOutcome.Accepted or CueOutcome.Repaired);
                summary = string.Create(CultureInfo.InvariantCulture, $"{ok} / {total} 合格");
            }

            list.Add(new AttemptItem(label, dotStyle, summary));
        }
        Attempts = list;
    }

    private void ApplySelectedAttempt()
    {
        if (CurrentRecord is not { } rec)
            return;

        BuildHeader();
        Filter = CueFilter.All;
        BeforeOpen = false;
        AfterOpen = false;
        OpenPart = null;
        showAllRows = false;

        Stats = TraceStats.For(rec);
        Steps = TraceTimeline.For(rec);
        Arrivals = ArrivalHistogram.For(rec);

        Composition = CompositionBand.For(rec, out var compTotal, out var compNote);
        CompositionTotal = compTotal;
        CompositionNote = compNote;

        Usage = UsageComparison.For(rec, out var usageNote);
        UsageNote = usageNote;

        if (IsSeries)
        {
            RequestParts = [];
            SystemPrompt = TraceRequestParts.ExtractMessageContent(rec.Request?.Body, "system") ?? "";
            Background = rec.Series?.Background;
            Glossary = rec.Series?.Glossary ?? [];
            Params = [];
            BeforeRows = [];
            AfterRows = [];
            BeforeLabel = "";
            AfterLabel = "";
            ItemsGroupLabel = "";
            allItemRows = [];
            VisibleRows = [];
            HiddenCount = 0;
            AttentionLabel = "需要注意 0";

            var searchLines = rec.Series is { Searches.Count: > 0 }
                ? rec.Series.Searches.Select(s => s.Failed
                    ? $"“{s.Query}” · 失败"
                    : string.Create(CultureInfo.InvariantCulture, $"“{s.Query}” · {s.Results} 条结果 · {s.Ms / 1000.0:0.0} 秒")).ToArray()
                : Array.Empty<string>();
            SeriesResult = new SeriesResultView(
                rec.Series?.Background,
                rec.Series?.Glossary ?? [],
                searchLines,
                rec.Series?.ParseError);
        }
        else
        {
            SeriesResult = null;
            var (parts, sys, bg, gl, prms) = TraceRequestParts.For(rec);
            RequestParts = parts;
            SystemPrompt = sys;
            Background = bg;
            Glossary = gl;
            Params = prms;

            var (before, items, after, groupLabel) = CueComparison.Build(rec);
            BeforeRows = before;
            AfterRows = after;
            BeforeLabel = before.Count > 0
                ? string.Create(CultureInfo.InvariantCulture, $"前文 {before[0].Number}–{before[^1].Number}（{before.Count} 条） · 只供模型理解上下文，不翻译")
                : "";
            AfterLabel = after.Count > 0
                ? string.Create(CultureInfo.InvariantCulture, $"后文 {after[0].Number}–{after[^1].Number}（{after.Count} 条） · 只供模型理解上下文，不翻译")
                : "";
            ItemsGroupLabel = groupLabel;
            allItemRows = items;
            AttentionLabel = string.Create(CultureInfo.InvariantCulture, $"需要注意 {items.Count(r => r.NeedsAttention)}");
            UpdateVisibleRows();
        }

        UpdateRawRequest();
        UpdateRawResponse();

        var id = SelectedAttempt >= 0 && SelectedAttempt < attemptIds.Count ? attemptIds[SelectedAttempt] : 0;
        FilePath = id > 0 ? store.FilePath(id) : null;
        FilePathShort = string.IsNullOrEmpty(FilePath) ? "" : PathText.EllipsizeMiddle(FilePath, 62);
    }

    private void UpdateVisibleRows()
    {
        IReadOnlyList<CueRow> filtered = Filter switch
        {
            CueFilter.Attention => allItemRows.Where(r => r.NeedsAttention).ToArray(),
            CueFilter.Glosses => allItemRows.Where(r => r.HasGlosses).ToArray(),
            CueFilter.Official => allItemRows.Where(r => r.SourceStyle == "official").ToArray(),
            CueFilter.Own => allItemRows.Where(r => r.SourceStyle == "own").ToArray(),
            CueFilter.Unmarked => allItemRows.Where(r => r.SourceStyle == "unk").ToArray(),
            _ => allItemRows
        };

        if (Filter == CueFilter.All && !showAllRows && filtered.Count > DefaultVisibleCueRows)
        {
            VisibleRows = filtered.Take(DefaultVisibleCueRows).ToArray();
            HiddenCount = filtered.Count - DefaultVisibleCueRows;
        }
        else
        {
            VisibleRows = filtered;
            HiddenCount = 0;
        }
    }

    private string SourceFilterLabel(string label, string style) =>
        FormattableString.Invariant($"{label} {allItemRows.Count(row => row.SourceStyle == style)}");

    private void UpdateRawRequest()
    {
        if (CurrentRecord is not { } rec)
        {
            RequestLines = [];
            RequestSize = "";
            return;
        }
        RequestLines = RawText.Request(rec, ExpandUser);
        var bytes = rec.Request is { Body.Length: > 0 } r ? Encoding.UTF8.GetByteCount(r.Body) : 0;
        RequestSize = string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024.0:0.0} KB");
    }

    private void UpdateRawResponse()
    {
        if (CurrentRecord is not { } rec)
        {
            ResponseLines = [];
            ResponseLabel = "";
            return;
        }
        ResponseLines = RawText.Response(rec, ShowStream);
        var sec = (rec.Response?.TotalMs ?? 0) / 1000.0;
        ResponseLabel = rec.Response?.Usage is { } u
            ? string.Create(CultureInfo.InvariantCulture, $"{u.CompletionTokens:N0} tokens · {sec:0.0} 秒")
            : string.Create(CultureInfo.InvariantCulture, $"{sec:0.0} 秒");
    }
}
