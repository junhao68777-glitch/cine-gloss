using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Threading;

namespace CineGloss.Presentation.Player.Translation;

public sealed class PlayerTranslations : IDisposable
{
    private static readonly TranslationDisplay EmptyDisplay =
        new(DisplaySource.None, null, new Dictionary<int, CueResult>());

    private readonly string mediaId;
    private readonly TranslationQueue queue;
    private readonly IUiDispatcher dispatcher;
    private bool disposed;

    public PlayerTranslations(string mediaId, TranslationQueue queue, IUiDispatcher dispatcher)
    {
        this.mediaId = mediaId;
        this.queue = queue;
        this.dispatcher = dispatcher;
        Display = EmptyDisplay;
        queue.Changed += OnQueueChanged;
    }

    public LoadedSubtitleTrack? Track { get; private set; }
    public TranslationDisplay Display { get; private set; }

    public event EventHandler? Changed;

    public void SetTrack(LoadedSubtitleTrack? track)
    {
        Track = track;
        RefreshDisplay();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public CueResult? ResultFor(int cueIndex) =>
        Display.Results.TryGetValue(cueIndex, out var result) ? result : null;

    public bool IsTranslating(int cueIndex)
    {
        if (ResultFor(cueIndex) is not null)
            return false;
        var snap = queue.Snapshot(mediaId);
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
        var trackHash = Track?.SourceHash;
        var sameMedia = string.Equals(e.MediaId, mediaId, StringComparison.Ordinal);
        var sameHash = !sameMedia &&
                       trackHash is not null &&
                       string.Equals(queue.Snapshot(e.MediaId)?.SourceHash, trackHash, StringComparison.Ordinal);
        if (!sameMedia && !sameHash)
            return;

        dispatcher.Post(() =>
        {
            if (disposed)
                return;
            RefreshDisplay();
            Changed?.Invoke(this, EventArgs.Empty);
        });
    }

    private void RefreshDisplay()
    {
        Display = Track is { } track
            ? queue.Display(track.SourceHash)
            : EmptyDisplay;
    }
}
