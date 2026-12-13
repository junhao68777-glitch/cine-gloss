using CineGloss.Core.Abstractions;
using CineGloss.Core.SeriesContext;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Queue;
using CineGloss.Core.Translation.Reference;
using CineGloss.Presentation.Text;
using CineGloss.Presentation.Threading;

namespace CineGloss.Presentation.Player.Translation;

public sealed class PlayerTranslations : IDisposable
{
    private static readonly TranslationDisplay EmptyDisplay =
        new(DisplaySource.None, null, new Dictionary<int, CueResult>());

    private readonly string mediaId;
    private readonly TranslationQueue queue;
    private readonly IUiDispatcher dispatcher;
    private readonly int? season;
    private readonly int? episode;
    private TimeSpan duration;
    private bool disposed;

    public PlayerTranslations(string mediaId, TranslationQueue queue, IUiDispatcher dispatcher, IMediaItemRepository? media = null)
    {
        this.mediaId = mediaId;
        this.queue = queue;
        this.dispatcher = dispatcher;
        if (media?.Find(mediaId) is { } item)
        {
            Series = SeriesRequests.From(item);
            season = item.Identification?.Season;
            episode = item.Identification?.Episode;
        }
        Display = EmptyDisplay;
        queue.Changed += OnQueueChanged;
    }

    public SeriesRequest? Series { get; }
    public SeriesContextRecord? LockedContext { get; private set; }
    public IReadOnlyList<GlossaryEntry> Glossary => LockedContext?.Glossary ?? [];
    public LoadedSubtitleTrack? Track { get; private set; }
    public ReferenceState? Reference { get; private set; }
    public string ReferenceFingerprint { get; private set; } = "";
    public TranslationJobKey? Key => Track is { } track ? new(mediaId, track.Track.Id) : null;
    public TranslationDisplay Display { get; private set; }
    public IReadOnlyList<ProgressSegment> Segments { get; private set; } = [];

    public event EventHandler? Changed;

    public bool IsDisplayOnly { get; private set; }

    public void SetTrack(LoadedSubtitleTrack? track, bool isDisplayOnly = false)
    {
        Track = track;
        IsDisplayOnly = isDisplayOnly;
        RefreshDisplay();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetReference(ReferenceState? state)
    {
        Reference = state;
        RefreshDisplay();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Re-resolves the cached translation, e.g. after the model or reasoning effort changed the cache key.</summary>
    public void Reload()
    {
        RefreshDisplay();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetDuration(TimeSpan totalDuration)
    {
        if (duration == totalDuration)
            return;
        duration = totalDuration;
        Segments = BuildSegments();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public TranslationJobRequest? CreateRequest(string title, int startCue, bool retranslate, bool allowSearch = false)
    {
        if (Track is not { Cues.Count: > 0 } track)
            return null;
        return new TranslationJobRequest(
            mediaId,
            title,
            track.Track.Id,
            track.Cues,
            track.SourceHash,
            Math.Clamp(startCue, 0, track.Cues.Count - 1),
            retranslate)
        {
            Series = Series,
            AllowSearch = allowSearch,
            Season = season,
            Episode = episode,
            TrackLabel = SubtitleTrackLabel.Short(track.Track),
            Reference = (Reference as ReferenceState.Ready)?.Reference,
            ReferenceSkip = (Reference as ReferenceState.Unavailable)?.Reason,
        };
    }

    public VideoTranslationStatus StatusFor(string trackId, string sourceHash) =>
        queue.TrackStatus(new TranslationJobKey(mediaId, trackId), sourceHash, Track?.Track.Id == trackId ? ReferenceFingerprint : null);

    public CueResult? ResultFor(int cueIndex) =>
        Display.Results.TryGetValue(cueIndex, out var result) ? result : null;

    public bool IsTranslating(int cueIndex)
    {
        if (ResultFor(cueIndex) is not null)
            return false;
        var snap = Key is { } key ? queue.Snapshot(key) : null;
        return snap is { State: JobState.Queued or JobState.PreparingContext or JobState.Running };
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        queue.Changed -= OnQueueChanged;
    }

    private void OnQueueChanged(object? sender, TranslationChanged e)
    {
        if (disposed)
            return;
        var key = new TranslationJobKey(e.MediaId, e.TrackId);
        var changedHash = queue.Snapshot(key)?.SourceHash;
        var sameMedia = string.Equals(e.MediaId, mediaId, StringComparison.Ordinal);
        if (!sameMedia && (changedHash is null || changedHash != Track?.SourceHash))
            return;

        dispatcher.Post(() =>
        {
            if (disposed)
                return;
            if (Key == key || (changedHash is not null && changedHash == Track?.SourceHash))
                RefreshDisplay();
            Changed?.Invoke(this, EventArgs.Empty);
        });
    }

    private void RefreshDisplay()
    {
        ReferenceFingerprint = Reference switch
        {
            ReferenceState.Ready ready => ready.Reference.Fingerprint,
            null when Track is { } current => queue.LinkedReferenceFingerprint(mediaId, current.Track.Id),
            _ => "",
        };
        Display = Track is { } track
            ? queue.Display(track.SourceHash, ReferenceFingerprint)
            : EmptyDisplay;
        LockedContext = queue.LockedContext(Display.Revision);
        Segments = BuildSegments();
    }

    private IReadOnlyList<ProgressSegment> BuildSegments()
    {
        if (Track is not { Cues.Count: > 0 } track)
            return [];

        var cues = track.Cues;
        var totalSeconds = Math.Max(duration.TotalSeconds, cues[^1].End.TotalSeconds);
        if (totalSeconds <= 0)
            return [];

        var snap = Key is { } key ? queue.Snapshot(key) : null;
        if (snap is { Rows.Count: > 0 })
        {
            var list = new List<ProgressSegment>(snap.Rows.Count);
            foreach (var row in snap.Rows)
            {
                SegmentKind? kind = row.State switch
                {
                    BatchState.Cached or BatchState.Succeeded => SegmentKind.Done,
                    BatchState.Requesting or BatchState.Retrying => SegmentKind.Active,
                    BatchState.Failed => SegmentKind.Failed,
                    _ => null
                };
                if (kind is null)
                    continue;
                if (row.FirstCue < 0 || row.LastCue >= cues.Count || row.LastCue < row.FirstCue)
                    continue;
                var start = Math.Clamp(cues[row.FirstCue].Start.TotalSeconds / totalSeconds, 0, 1);
                var end = Math.Clamp(cues[row.LastCue].End.TotalSeconds / totalSeconds, start, 1);
                if (end > start)
                    list.Add(new ProgressSegment(start, end - start, kind.Value));
            }
            return list;
        }

        if (Display.Results.Count == 0)
            return [];

        var segments = new List<ProgressSegment>();
        var i = 0;
        while (i < cues.Count)
        {
            if (!Display.Results.ContainsKey(cues[i].Index))
            {
                i++;
                continue;
            }
            var first = i;
            while (i + 1 < cues.Count && Display.Results.ContainsKey(cues[i + 1].Index))
                i++;
            var start = Math.Clamp(cues[first].Start.TotalSeconds / totalSeconds, 0, 1);
            var end = Math.Clamp(cues[i].End.TotalSeconds / totalSeconds, start, 1);
            if (end > start)
                segments.Add(new ProgressSegment(start, end - start, SegmentKind.Done));
            i++;
        }
        return segments;
    }
}
