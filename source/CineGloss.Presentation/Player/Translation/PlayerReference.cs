using CineGloss.Core.Abstractions;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Queue;
using CineGloss.Core.Translation.Reference;
using CineGloss.Presentation.Text;
using CineGloss.Presentation.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Player.Translation;

public sealed record ReferenceItem(string? TrackId, string Label, string Aside, bool SeparatorBefore);

public sealed partial class PlayerReference : ObservableObject, IDisposable
{
    private readonly string mediaId;
    private readonly IReferenceChoiceRepository choices;
    private readonly TranslationQueue queue;
    private readonly PlayerTranslations translations;
    private readonly IUiDispatcher dispatcher;
    private SubtitleLoadResult? source;
    private LoadedSubtitleTrack? english;
    private IReadOnlyDictionary<string, CueContentStats>? stats;
    private IReadOnlyList<ReferenceCandidate> candidates = [];
    private ReferenceCandidate? automatic;
    private ReferenceCandidate? selected;
    private bool disposed;

    [ObservableProperty] public partial bool IsLoading { get; private set; } = true;
    [ObservableProperty] public partial bool IsAvailable { get; private set; }
    [ObservableProperty] public partial IReadOnlyList<ReferenceItem> Items { get; private set; } = [];
    [ObservableProperty] public partial int SelectedIndex { get; private set; } = -1;
    [ObservableProperty] public partial string BoxText { get; private set; } = "";
    [ObservableProperty] public partial bool CanOpen { get; private set; }
    [ObservableProperty] public partial bool IsLocked { get; private set; }
    [ObservableProperty] public partial string NoteText { get; private set; } = "";
    [ObservableProperty] public partial bool NoteIsWarning { get; private set; }
    [ObservableProperty] public partial ReferenceState? State { get; private set; }

    public PlayerReference(string mediaId, IReferenceChoiceRepository choices, TranslationQueue queue,
        PlayerTranslations translations, IUiDispatcher dispatcher)
    {
        this.mediaId = mediaId;
        this.choices = choices;
        this.queue = queue;
        this.translations = translations;
        this.dispatcher = dispatcher;
        IsLocked = HasActiveJob();
        queue.Changed += OnQueueChanged;
    }

    public event EventHandler? Changed;

    public void SetSource(SubtitleLoadResult? result, LoadedSubtitleTrack? englishTrack)
    {
        if (!ReferenceEquals(source, result))
            stats = result?.Loaded.ToDictionary(kv => kv.Key, kv => CueContentStats.From(kv.Value.Cues), StringComparer.Ordinal);
        source = result;
        english = englishTrack;
        IsLoading = false;
        IsAvailable = result is not null && englishTrack is not null;
        if (result is null || englishTrack is null)
        {
            candidates = [];
            automatic = selected = null;
            Items = [];
            SelectedIndex = -1;
            BoxText = "";
            CanOpen = false;
            Publish(null);
            return;
        }

        candidates = ReferenceTrackScorer.Candidates(result.Tracks, englishTrack.Track.Id, stats);
        automatic = ReferenceTrackScorer.AutoSelect(candidates, englishTrack.Cues.Count);
        var saved = choices.Find(mediaId);
        var choice = saved?.Mode == ReferenceChoiceMode.None ? null
            : candidates.FirstOrDefault(candidate => candidate.Track.Id == saved?.TrackId) ?? automatic;
        CanOpen = candidates.Count > 0;
        Items = CanOpen
            ? [.. candidates.Select(candidate => new ReferenceItem(candidate.Track.Id, ReferenceText.MenuLabel(candidate),
                ReferenceText.Aside(candidate.Kind, candidate == automatic), false)),
                new(null, ReferenceText.Disable, ReferenceText.DisableAside, true)]
            : [new(null, ReferenceText.NoChinese, "", false)];
        ApplySelection(choice);
    }

    public string? Select(string? trackId)
    {
        if (!CanOpen || IsLocked || HasActiveJob() || selected?.Track.Id == trackId)
            return null;
        var candidate = candidates.FirstOrDefault(candidate => candidate.Track.Id == trackId);
        if (trackId is not null && candidate is null)
            return null;

        var translated = translations.Display.Source is DisplaySource.CurrentReady or DisplaySource.OldConfig;
        choices.Save(candidate is null
            ? new(mediaId, ReferenceChoiceMode.None, "")
            : new(mediaId, ReferenceChoiceMode.Track, candidate.Track.Id));
        ApplySelection(candidate);
        return ReferenceText.SelectToast(candidate is null ? null : ReferenceText.Name(candidate.Track, candidate.Kind), translated);
    }

    private void ApplySelection(ReferenceCandidate? candidate)
    {
        selected = candidate;
        SelectedIndex = Items.Select((item, index) => (item, index)).First(pair => pair.item.TrackId == candidate?.Track.Id).index;
        BoxText = Items[SelectedIndex].Label;
        if (candidate is not null && candidate == automatic)
            BoxText += ReferenceText.AutoSuffix;

        var state = candidate is null
            ? new ReferenceState.Unavailable(CanOpen ? ReferenceSkipReason.UserDisabled : ReferenceSkipReason.NoChineseTrack)
            : source!.Loaded.TryGetValue(candidate.Track.Id, out var loaded)
                ? ReferencePreparation.Prepare(candidate, ReferenceText.TrackLabel(candidate.Track, candidate.Kind), loaded.Cues, english!.Cues)
                : new ReferenceState.Unavailable(ReferenceSkipReason.ReadFailed);
        Publish(state);
    }

    private void Publish(ReferenceState? state)
    {
        State = state;
        RefreshNote();
        translations.SetReference(state);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshNote()
    {
        var reason = (State as ReferenceState.Unavailable)?.Reason;
        NoteIsWarning = reason is ReferenceSkipReason.TimingMismatch or ReferenceSkipReason.ReadFailed;
        NoteText = reason switch
        {
            ReferenceSkipReason.NoChineseTrack or ReferenceSkipReason.UserDisabled => ReferenceText.NoteOff,
            ReferenceSkipReason.TimingMismatch => ReferenceText.NoteTimingMismatch,
            ReferenceSkipReason.ReadFailed => ReferenceText.NoteReadFailed,
            _ when State is null => "",
            _ when IsLocked => TranslationModelChoice.LockedHint,
            _ => ReferenceText.NoteNormal + (selected?.Kind == ReferenceKind.Traditional ? ReferenceText.NoteTraditionalSuffix : ""),
        };
    }

    private bool HasActiveJob() => queue.ActiveJobs.Any(job => job.MediaId == mediaId);

    private void OnQueueChanged(object? sender, TranslationChanged change)
    {
        if (change.MediaId != mediaId)
            return;

        dispatcher.Post(() =>
        {
            if (disposed)
                return;
            var locked = HasActiveJob();
            if (IsLocked == locked)
                return;
            IsLocked = locked;
            RefreshNote();
            Changed?.Invoke(this, EventArgs.Empty);
        });
    }

    public void Dispose()
    {
        disposed = true;
        queue.Changed -= OnQueueChanged;
    }
}
