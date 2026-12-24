using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Player.Translation;
using CineGloss.Presentation.Text;
using CineGloss.Presentation.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using ITimer = CineGloss.Presentation.Threading.ITimer;

namespace CineGloss.Presentation.Player.Subtitles;

public enum SubtitleLoadStatus { Loading, Ready, NoCandidates, Failed }

public sealed partial class PlayerSubtitles : ObservableObject, IAsyncDisposable
{
    private readonly PlayerSession session;
    private readonly ISubtitleSource source;
    private readonly SubtitleLoader loader;
    private readonly IPlaybackEngine engine;
    private readonly IUiDispatcher dispatcher;
    private readonly IAppLog log;
    private readonly ISubtitleChoiceRepository choices;
    private readonly ISettingsStore settings;
    private readonly PlayerTranslations? translations;
    private readonly PlayerReference? reference;
    private readonly LineTranslationReveal? reveal;
    private readonly SubtitleClock clock;
    private readonly ITimer tickTimer;

    private CancellationTokenSource? loadCts;
    private PlaybackState? lastState;
    private bool started;
    private bool disposed;
    private bool externalFilesAdded;
    private string? appliedEngineTrackId;
    private bool? appliedEngineVisible;
    private CueTimeAligner? aligner;
    private IReadOnlyDictionary<string, CueContentStats>? trackStatistics;
    private int lastProgressPercent = -1;
    private int[] lastActiveIndices = [];
    private SubtitleDisplayMode lastLinesMode;
    private bool lastLinesOriginalAss;
    private OriginalModeTranslation lastOriginalModeTranslation;
    private int? lastRevealedCue;
    private string? pendingSelectTrackId;

    [ObservableProperty] public partial SubtitleLoadStatus Status { get; private set; } = SubtitleLoadStatus.Loading;
    [ObservableProperty] public partial SubtitleFailureReason FailureReason { get; private set; }
    [ObservableProperty] public partial double? LoadProgress { get; private set; }
    [ObservableProperty] public partial SubtitleLoadResult? Result { get; private set; }
    [ObservableProperty] public partial LoadedSubtitleTrack? SelectedTrack { get; private set; }
    [ObservableProperty] public partial string? AutoTrackId { get; private set; }
    [ObservableProperty] public partial IReadOnlyList<SubtitleTrackItem> TrackItems { get; private set; } = [];
    [ObservableProperty, NotifyPropertyChangedFor(nameof(EffectiveMode))]
    public partial SubtitleDisplayMode Mode { get; private set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(EffectiveMode))]
    public partial bool IsDisplayOnly { get; private set; }
    [ObservableProperty] public partial SubtitleSettings Style { get; private set; }
    [ObservableProperty] public partial IReadOnlyList<SubtitleLine> CurrentLines { get; private set; } = [];
    [ObservableProperty] public partial SubtitleLine? CurrentListLine { get; private set; }
    [ObservableProperty] public partial string? StatusText { get; private set; }
    [ObservableProperty] public partial bool IsOriginalAssStyle { get; private set; }
    [ObservableProperty] public partial bool CanUseOriginalAssStyle { get; private set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasCues))]
    public partial CueTimeline? Timeline { get; private set; }
    [ObservableProperty] public partial bool IsLooping { get; private set; }
    [ObservableProperty] public partial IReadOnlyList<SubtitleListItem> ListItems { get; private set; } = [];
    [ObservableProperty] public partial int? CurrentListIndex { get; private set; }
    private bool lastUsesOnDemandButton;
    private int? lastListLineIndex;

    public PlayerSubtitles(
        PlayerSession session,
        ISubtitleSource source,
        SubtitleLoader loader,
        IPlaybackEngine engine,
        IUiDispatcher dispatcher,
        IAppLog log,
        ISubtitleChoiceRepository choices,
        ISettingsStore settings,
        ITimerFactory timers,
        Func<TimeSpan> elapsed,
        PlayerTranslations? translations = null,
        LineTranslationReveal? reveal = null,
        PlayerReference? reference = null)
    {
        this.session = session;
        this.source = source;
        this.loader = loader;
        this.engine = engine;
        this.dispatcher = dispatcher;
        this.log = log;
        this.choices = choices;
        this.settings = settings;
        this.translations = translations;
        this.reveal = reveal;
        this.reference = reference;
        clock = new SubtitleClock(elapsed);
        Style = settings.Current.Subtitle;
        Mode = Style.DisplayMode;
        lastLinesMode = EffectiveMode;
        tickTimer = timers.Create(TimeSpan.FromMilliseconds(15), repeating: true);
        tickTimer.Tick += OnTick;
        if (translations is not null)
            translations.Changed += OnTranslationsChanged;
    }

    public TimeSpan Position => clock.Now;
    public bool HasCues => Timeline is { Cues.Count: > 0 };
    public SubtitleDisplayMode EffectiveMode => IsDisplayOnly ? SubtitleDisplayMode.Original : Mode;

    public bool UsesOnDemandButton =>
        !IsDisplayOnly &&
        EffectiveMode == SubtitleDisplayMode.Original &&
        settings.Current.Subtitle.OriginalModeTranslation == OriginalModeTranslation.OnDemand;

    public string? ToggleLineTranslation()
    {
        if (IsDisplayOnly)
            return "中文字幕没有译文";
        if (reveal is null)
            return null;
        var hint = reveal.Toggle(EffectiveMode, ActiveCueIndex());
        RefreshCurrentLines(force: true);
        return hint;
    }

    public string? ToggleTranslation(int cueIndex)
    {
        if (IsDisplayOnly)
            return "中文字幕没有译文";
        if (reveal is null)
            return null;
        var hint = reveal.Toggle(EffectiveMode, cueIndex);
        RefreshCurrentLines(force: true, updateReveal: false);
        return hint;
    }

    public void OnManualPause()
    {
        if (IsDisplayOnly || reveal is null)
            return;
        reveal.OnManualPause(EffectiveMode, ActiveCueIndex());
        RefreshCurrentLines(force: true);
    }

    private int? ActiveCueIndex()
    {
        var active = Timeline?.ActiveAt(clock.Now);
        return active is { Count: > 0 } ? active[0].Index : null;
    }

    public string? JumpPrevious() => JumpToTarget(CueNavigation.Previous);
    public string? JumpNext() => JumpToTarget(CueNavigation.Next);
    public string? Replay() => JumpToTarget(CueNavigation.Replay);

    public string? JumpTo(int cueIndex)
    {
        if (Timeline is not { } timeline || cueIndex < 0 || cueIndex >= timeline.Cues.Count)
            return null;
        var target = timeline.Cues[cueIndex];
        if (IsLooping)
            engine.SetLoop(target.Start, target.End);
        engine.Seek(target.Start);
        return null;
    }

    public string? ToggleLoop()
    {
        if (IsLooping)
            return ClearLoop();
        if (Timeline is not { Cues.Count: > 0 } timeline)
            return "没有可用的字幕";
        if (CueNavigation.Replay(timeline, Position) is not { } target)
            return null;
        IsLooping = true;
        engine.SetLoop(target.Start, target.End);
        engine.Seek(target.Start);
        return "单句循环：开";
    }

    public string? ClearLoop()
    {
        if (!IsLooping)
            return null;
        IsLooping = false;
        engine.SetLoop(null, null);
        return "单句循环：关";
    }

    private string? JumpToTarget(Func<CueTimeline, TimeSpan, Cue?> select)
    {
        if (Timeline is not { Cues.Count: > 0 } timeline)
            return "没有可用的字幕";
        if (select(timeline, Position) is not { } target)
            return null;
        if (IsLooping)
            engine.SetLoop(target.Start, target.End);
        engine.Seek(target.Start);
        return null;
    }

    public void Start()
    {
        if (started || disposed)
            return;
        started = true;
        BeginLoad();
    }

    public bool Retry()
    {
        if (disposed || Status != SubtitleLoadStatus.Failed)
            return false;
        started = true;
        Status = SubtitleLoadStatus.Loading;
        BeginLoad();
        return true;
    }

    public void ReloadAndSelect(string trackId)
    {
        if (disposed || string.IsNullOrEmpty(trackId))
            return;
        started = true;
        pendingSelectTrackId = trackId;
        BeginLoad();
    }

    private void BeginLoad()
    {
        if (loadCts is { } previous)
        {
            previous.Cancel();
            previous.Dispose();
        }
        LoadProgress = null;
        lastProgressPercent = -1;
        FailureReason = SubtitleFailureReason.None;
        UpdateStatusText();
        var cts = new CancellationTokenSource();
        loadCts = cts;
        var progress = new SyncProgress(OnProgressReported);
        _ = Task.Run(() => RunLoadAsync(progress, cts.Token));
    }

    public string? SelectTrack(string trackId)
    {
        if (Result is null ||
            !Result.Loaded.TryGetValue(trackId, out var loaded) ||
            !IsSelectableTrack(loaded.Track) ||
            string.Equals(SelectedTrack?.Track.Id, trackId, StringComparison.Ordinal))
            return null;

        ClearLoop();
        IsOriginalAssStyle = false;
        SetSelectedTrack(loaded);
        choices.Save(new SubtitleChoice(session.MediaId, trackId, UseOriginalAssStyle: false));
        RebuildTrackItems();
        SyncEngine();
        UpdateTimer();
        RefreshCurrentLines(force: true);
        return $"字幕：{SubtitleTrackLabel.Name(loaded.Track)}";
    }

    public string CycleMode()
    {
        if (IsDisplayOnly)
            return "中文字幕只显示原文";
        if (IsOriginalAssStyle)
            return "原样模式不能切换显示模式";
        var next = EffectiveMode switch
        {
            SubtitleDisplayMode.Original => SubtitleDisplayMode.Bilingual,
            SubtitleDisplayMode.Bilingual => SubtitleDisplayMode.Translation,
            _ => SubtitleDisplayMode.Original
        };
        return SetMode(next);
    }

    public string SetMode(SubtitleDisplayMode mode)
    {
        if (IsDisplayOnly)
            return "中文字幕只显示原文";

        Mode = mode;
        settings.Update(current => current with { Subtitle = current.Subtitle with { DisplayMode = mode } });
        Style = settings.Current.Subtitle;
        RebuildListItems();
        RefreshCurrentLines(force: true);
        return mode switch
        {
            SubtitleDisplayMode.Original => "字幕：原文",
            SubtitleDisplayMode.Bilingual => "字幕：双语",
            _ => "字幕：译文"
        };
    }

    public string? ToggleOriginalAssStyle()
    {
        if (!CanUseOriginalAssStyle || SelectedTrack is null)
            return null;
        IsOriginalAssStyle = !IsOriginalAssStyle;
        choices.Save(new SubtitleChoice(session.MediaId, SelectedTrack.Track.Id, IsOriginalAssStyle));
        SyncEngine();
        UpdateTimer();
        RefreshCurrentLines(force: true);
        return IsOriginalAssStyle ? "字幕：原样样式" : "字幕：学习模式";
    }

    public void OnPlaybackState(PlaybackState state)
    {
        if (disposed)
            return;
        lastState = state;
        clock.Update(state.Position, state.Speed, state.IsPaused || state.IsBuffering);
        if (state.IsLoaded)
            SyncEngine();

        if (aligner is not null &&
            appliedEngineTrackId is not null &&
            string.Equals(state.SelectedSubtitleTrackId, appliedEngineTrackId, StringComparison.Ordinal) &&
            state.EngineSubtitle is { } sub &&
            aligner.Observe(sub.Start, sub.Text) &&
            aligner.Offset is { } offset)
        {
            var applied = Math.Abs(offset.Ticks) > CueTimeAligner.Threshold.Ticks;
            if (applied && SelectedTrack is { } current)
            {
                var shifted = current with { Cues = CueTimeAligner.Shift(current.Cues, offset) };
                SelectedTrack = shifted;
                Timeline = new CueTimeline(shifted.Cues);
                RebuildListItems();
                RefreshCurrentLines(force: true);
            }
            log.Write("subtitle.aligned", FormattableString.Invariant(
                $"offset_ms={(long)Math.Round(offset.TotalMilliseconds)} applied={(applied ? "true" : "false")}"));
        }

        UpdateTimer();
        RefreshCurrentLines(force: false);
    }

    public ValueTask DisposeAsync()
    {
        if (!disposed)
        {
            disposed = true;
            if (translations is not null)
                translations.Changed -= OnTranslationsChanged;
            tickTimer.Tick -= OnTick;
            tickTimer.Dispose();
            if (loadCts is { } cts)
            {
                cts.Cancel();
                cts.Dispose();
                loadCts = null;
            }
        }
        return ValueTask.CompletedTask;
    }

    private void OnTranslationsChanged(object? sender, EventArgs e)
    {
        if (disposed)
            return;
        RebuildTrackItems();
        RebuildListItems();
        RefreshCurrentLines(force: true);
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (!disposed)
            RefreshCurrentLines(force: false);
    }

    private async Task RunLoadAsync(IProgress<double> progress, CancellationToken ct)
    {
        try
        {
            var result = await loader.LoadAsync(session.MediaId, session.Source.Identity, source, progress, ct)
                .ConfigureAwait(false);
            if (!ct.IsCancellationRequested)
                dispatcher.Post(() => ApplyLoaded(result));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (!ct.IsCancellationRequested)
                dispatcher.Post(() => ApplyFailed(ex));
        }
    }

    private void OnProgressReported(double value)
    {
        var clamped = Math.Clamp(value, 0, 1);
        var percent = (int)Math.Round(clamped * 100);
        if (percent == lastProgressPercent)
            return;
        lastProgressPercent = percent;
        dispatcher.Post(() =>
        {
            if (!disposed && Status == SubtitleLoadStatus.Loading)
            {
                LoadProgress = clamped;
                UpdateStatusText();
            }
        });
    }

    private void ApplyLoaded(SubtitleLoadResult result)
    {
        if (disposed)
            return;
        LoadProgress = null;
        Result = result;

        var cueCounts = result.Loaded.ToDictionary(kv => kv.Key, kv => kv.Value.Cues.Count, StringComparer.Ordinal);
        trackStatistics = result.Loaded.ToDictionary(kv => kv.Key, kv => CueContentStats.From(kv.Value.Cues), StringComparer.Ordinal);
        AutoTrackId = SubtitleTrackScorer.Choose(result.Tracks, cueCounts, trackStatistics);

        LoadedSubtitleTrack? chosen = null;
        var saved = choices.Find(session.MediaId);
        var restoreOriginalAss = false;
        var requestedTrackId = pendingSelectTrackId;
        pendingSelectTrackId = null;
        if (requestedTrackId is not null &&
            result.Loaded.TryGetValue(requestedTrackId, out var requestedTrack) &&
            IsSelectableTrack(requestedTrack.Track))
        {
            chosen = requestedTrack;
            restoreOriginalAss = false;
            choices.Save(new SubtitleChoice(session.MediaId, requestedTrackId, UseOriginalAssStyle: false));
        }
        else if (saved is not null && result.Loaded.TryGetValue(saved.TrackId, out var savedTrack) && IsSelectableTrack(savedTrack.Track))
        {
            chosen = savedTrack;
            restoreOriginalAss = saved.UseOriginalAssStyle &&
                savedTrack.Track.Format is SubtitleFormat.Ass or SubtitleFormat.Ssa;
        }
        else if (AutoTrackId is not null && result.Loaded.TryGetValue(AutoTrackId, out var autoTrack))
        {
            chosen = autoTrack;
        }
        else if (SubtitleTrackScorer.ChooseDisplayOnly(result.Tracks, cueCounts, trackStatistics) is { } displayTrackId)
        {
            chosen = result.Loaded[displayTrackId];
        }
        else
        {
            foreach (var track in result.Tracks)
            {
                if (IsSelectableTrack(track) && result.Loaded.TryGetValue(track.Id, out var fallback))
                {
                    chosen = fallback;
                    break;
                }
            }
        }

        IsOriginalAssStyle = restoreOriginalAss;
        SetSelectedTrack(chosen);
        var failed = result.Tracks.Any(track => IsSelectableTrack(track) && result.Failed.Contains(track.Id));
        if (chosen is not null)
        {
            FailureReason = SubtitleFailureReason.None;
            Status = SubtitleLoadStatus.Ready;
        }
        else if (failed)
        {
            FailureReason = result.Tracks
                .Where(track => IsSelectableTrack(track) && result.FailureReasons.ContainsKey(track.Id))
                .Any(track => SubtitleFailureClassifier.FromTypeName(result.FailureReasons[track.Id]) == SubtitleFailureReason.Read)
                ? SubtitleFailureReason.Read
                : SubtitleFailureReason.Content;
            Status = SubtitleLoadStatus.Failed;
        }
        else
        {
            FailureReason = SubtitleFailureReason.None;
            Status = SubtitleLoadStatus.NoCandidates;
        }

        UpdateStatusText();
        RebuildTrackItems();
        SyncEngine();
        UpdateTimer();
        RefreshCurrentLines(force: true);
    }

    private void ApplyFailed(Exception ex)
    {
        if (disposed)
            return;
        LoadProgress = null;
        FailureReason = SubtitleFailureClassifier.FromException(ex);
        Status = SubtitleLoadStatus.Failed;
        TrackItems = [];
        reference?.SetSource(null, null);
        UpdateStatusText();
        log.Write("subtitle.failed", $"track=all reason={ex.GetType().Name}");
    }

    private void SetSelectedTrack(LoadedSubtitleTrack? track)
    {
        SelectedTrack = track;
        IsDisplayOnly = track is not null && IsDisplayOnlyTrack(track.Track);
        if (IsDisplayOnly)
            reveal?.OnCurrentCueChanged(null, isPaused: false);
        CanUseOriginalAssStyle = track?.Track.Format is SubtitleFormat.Ass or SubtitleFormat.Ssa;
        Timeline = track is not null ? new CueTimeline(track.Cues) : null;
        aligner = track is { Track.IsExternal: false } ? new CueTimeAligner(track.Cues) : null;
        var translationTrack = IsDisplayOnly ? null : track;
        translations?.SetTrack(translationTrack, isDisplayOnly: IsDisplayOnly);
        reference?.SetSource(Result, translationTrack);
        RebuildListItems();
    }

    private void RebuildListItems()
    {
        if (Timeline is not { Cues.Count: > 0 } timeline)
        {
            ListItems = [];
            return;
        }
        var items = new SubtitleListItem[timeline.Cues.Count];
        for (var i = 0; i < timeline.Cues.Count; i++)
        {
            var cue = timeline.Cues[i];
            items[i] = new SubtitleListItem(cue.Index, TimeText.Format(cue.Start), PresentCue(cue, allowReveal: false));
        }
        ListItems = items;
    }

    private void UpdateStatusText()
    {
        if (Status == SubtitleLoadStatus.Loading && (Timeline is null || Timeline.Cues.Count == 0))
            StatusText = FormattableString.Invariant($"正在读取字幕… {(int)Math.Round((LoadProgress ?? 0) * 100)}%");
        else
            StatusText = null;
    }

    private void UpdateTimer()
    {
        var shouldRun = !disposed &&
            lastState is { IsLoaded: true, IsPaused: false } &&
            Timeline is { Cues.Count: > 0 } &&
            !IsOriginalAssStyle;
        if (shouldRun)
            tickTimer.Start();
        else
            tickTimer.Stop();
    }

    private void RefreshCurrentLines(bool force, bool updateReveal = true)
    {
        CurrentListIndex = Timeline?.ReferenceIndex(clock.Now);
        var usesButton = UsesOnDemandButton;
        if (usesButton != lastUsesOnDemandButton)
        {
            lastUsesOnDemandButton = usesButton;
            OnPropertyChanged(nameof(UsesOnDemandButton));
        }

        if (IsOriginalAssStyle || Timeline is null)
        {
            if (CurrentLines.Count > 0)
            {
                lastActiveIndices = [];
                lastLinesOriginalAss = IsOriginalAssStyle;
                CurrentLines = [];
            }
            if (CurrentListLine is not null)
            {
                lastListLineIndex = null;
                CurrentListLine = null;
            }
            return;
        }

        var active = Timeline.ActiveAt(clock.Now);
        int? activeCue = active.Count > 0 ? active[0].Index : null;
        int? revealCue = activeCue ?? (CurrentListIndex is { } idx && idx >= 0 && idx < Timeline.Cues.Count
            ? Timeline.Cues[idx].Index
            : null);
        if (updateReveal && !IsDisplayOnly)
            reveal?.OnCurrentCueChanged(revealCue, lastState?.IsPaused == true);
        var currentRevealed = IsDisplayOnly ? null : reveal?.RevealedCue;

        if (!force &&
            lastLinesMode == EffectiveMode &&
            lastLinesOriginalAss == IsOriginalAssStyle &&
            lastOriginalModeTranslation == settings.Current.Subtitle.OriginalModeTranslation &&
            lastRevealedCue == currentRevealed &&
            lastListLineIndex == CurrentListIndex &&
            SameIndices(lastActiveIndices, active))
            return;

        lastActiveIndices = active.Select(c => c.Index).ToArray();
        lastLinesMode = EffectiveMode;
        lastLinesOriginalAss = IsOriginalAssStyle;
        lastOriginalModeTranslation = settings.Current.Subtitle.OriginalModeTranslation;
        lastRevealedCue = currentRevealed;
        lastListLineIndex = CurrentListIndex;
        CurrentLines = active.Select(c => PresentCue(c, allowReveal: true)).ToArray();
        CurrentListLine = CurrentListIndex is { } listIdx && listIdx >= 0 && listIdx < Timeline.Cues.Count
            ? PresentCue(Timeline.Cues[listIdx], allowReveal: true)
            : null;
    }

    private SubtitleLine PresentCue(Cue cue, bool allowReveal)
    {
        if (IsDisplayOnly)
            return SubtitleLinePresenter.Present(cue, EffectiveMode, translation: null, isTranslating: false, revealed: false);

        var result = translations?.ResultFor(cue.Index);
        var text = result is not null ? CueText.ForDisplay(result.Translation) : null;
        var isTranslating = translations?.IsTranslating(cue.Index) == true;
        var revealed = allowReveal && reveal?.RevealedCue == cue.Index;
        // The blur only applies on screen; the subtitle list (allowReveal false) keeps original-only lines.
        var originalModeTranslation = allowReveal ? settings.Current.Subtitle.OriginalModeTranslation : OriginalModeTranslation.OnDemand;
        return SubtitleLinePresenter.Present(cue, EffectiveMode, text, isTranslating, revealed, originalModeTranslation);
    }

    private static bool SameIndices(int[] previous, IReadOnlyList<Cue> active)
    {
        if (previous.Length != active.Count)
            return false;
        for (var i = 0; i < previous.Length; i++)
        {
            if (previous[i] != active[i].Index)
                return false;
        }
        return true;
    }

    private void RebuildTrackItems()
    {
        if (Result is null)
        {
            TrackItems = [];
            return;
        }
        var failedSet = new HashSet<string>(Result.Failed, StringComparer.Ordinal);
        var items = new List<SubtitleTrackItem>();
        var displayOnlyItems = new List<SubtitleTrackItem>();
        foreach (var track in Result.Tracks)
        {
            var isDisplayOnly = IsDisplayOnlyTrack(track);
            if (!isDisplayOnly && !IsTranslationTrack(track))
                continue;
            var isLoaded = Result.Loaded.TryGetValue(track.Id, out var loaded);
            var isFailed = failedSet.Contains(track.Id);
            var isAuto = string.Equals(track.Id, AutoTrackId, StringComparison.Ordinal);
            var isSelected = string.Equals(track.Id, SelectedTrack?.Track.Id, StringComparison.Ordinal);
            var isEnabled = isLoaded && track.Format != SubtitleFormat.Graphic;
            var isAss = track.Format is SubtitleFormat.Ass or SubtitleFormat.Ssa;
            var name = SubtitleTrackLabel.Name(track);
            var detail = SubtitleTrackLabel.Detail(track, loaded?.Cues.Count, isAuto: false, isFailed);
            var label = SubtitleTrackLabel.Format(track, loaded?.Cues.Count, isAuto, isFailed);
            var (badge, kind) = !isDisplayOnly && isEnabled && loaded is not null && translations is not null
                ? TrackStatusText.Badge(translations.StatusFor(track.Id, loaded.SourceHash))
                : (null, TrackBadgeKind.None);
            var item = new SubtitleTrackItem(track.Id, label, isSelected, isEnabled, isAss, badge, kind, isDisplayOnly)
            {
                Name = name,
                Detail = detail,
                IsAuto = isAuto
            };
            (isDisplayOnly ? displayOnlyItems : items).Add(item);
        }
        items.AddRange(displayOnlyItems);
        if (!TrackItems.SequenceEqual(items))
            TrackItems = items;
    }

    private bool IsTranslationTrack(SubtitleTrack track) =>
        SubtitleLanguage.IsEnglish(track.Language) ||
        (SubtitleLanguage.IsUnknown(track.Language) && trackStatistics?.GetValueOrDefault(track.Id)?.LooksChinese != true);

    private bool IsDisplayOnlyTrack(SubtitleTrack track) =>
        SubtitleTrackScorer.IsDisplayOnlyCandidate(track, trackStatistics?.GetValueOrDefault(track.Id));

    private bool IsSelectableTrack(SubtitleTrack track) => IsTranslationTrack(track) || IsDisplayOnlyTrack(track);

    private void SyncEngine()
    {
        if (Result is null || lastState is not { IsLoaded: true } state)
            return;

        if (!externalFilesAdded)
        {
            externalFilesAdded = true;
            foreach (var track in Result.Tracks)
            {
                if (track.IsExternal && Result.Loaded.ContainsKey(track.Id) && !string.IsNullOrEmpty(track.ExternalPath))
                    engine.AddSubtitleFile(track.ExternalPath);
            }
        }

        if (SelectedTrack is { } current)
        {
            var mpvId = EngineTrackMatcher.Find(current.Track, state.Tracks);
            if (mpvId is not null &&
                (!string.Equals(mpvId, appliedEngineTrackId, StringComparison.Ordinal) || appliedEngineVisible != IsOriginalAssStyle))
            {
                appliedEngineTrackId = mpvId;
                appliedEngineVisible = IsOriginalAssStyle;
                engine.SetEngineSubtitle(mpvId, visible: IsOriginalAssStyle);
            }
        }
    }

    private sealed class SyncProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }
}
