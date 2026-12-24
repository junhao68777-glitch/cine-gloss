using System.ComponentModel;
using CineGloss.App.Android.Lexicon;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Core.Translation.Tracing;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Player.Translation;
using CineGloss.Presentation.Threading;

namespace CineGloss.App.Android.Playback;

internal sealed class PlayerTranslationSession : IDisposable
{
    private readonly TranslationQueue queue;
    private readonly AndroidLexicon lexicon;
    private readonly IUiDispatcher dispatcher;
    private PlayerSubtitles? subtitles;
    private IDisposable? stateSubscription;
    private int? lastReportedCue;
    private TranslationJobKey? lastReportedTrack;
    private bool disposed;

    public PlayerTranslationSession(
        PlayerSession session,
        TranslationQueue queue,
        IUiDispatcher dispatcher,
        IMediaItemRepository media,
        IReferenceChoiceRepository referenceChoices,
        ISettingsStore settings,
        IModelCatalog modelCatalog,
        IRequestTraceStore traces,
        AndroidLexicon lexicon)
    {
        this.queue = queue;
        this.lexicon = lexicon;
        this.dispatcher = dispatcher;
        Translations = new PlayerTranslations(session.MediaId, queue, dispatcher, media);
        Reference = new PlayerReference(session.MediaId, referenceChoices, queue, Translations, dispatcher);
        Reveal = new LineTranslationReveal(settings);
        Panel = new TranslationPanelViewModel(
            queue,
            Translations,
            retranslate => Translations.CreateRequest(session.Title, subtitles?.CurrentListIndex ?? 0, retranslate),
            dispatcher,
            traces);
        ModelChoice = new TranslationModelChoice(settings, queue, modelCatalog, dispatcher);
    }

    public PlayerTranslations Translations { get; }
    public PlayerReference Reference { get; }
    public LineTranslationReveal Reveal { get; }
    public TranslationPanelViewModel Panel { get; }
    public TranslationModelChoice ModelChoice { get; }

    public void Attach(PlayerSubtitles target, IPlaybackEngine engine)
    {
        if (disposed)
            return;
        if (subtitles is not null)
            subtitles.PropertyChanged -= OnSubtitlesChanged;
        stateSubscription?.Dispose();

        subtitles = target;
        subtitles.PropertyChanged += OnSubtitlesChanged;
        stateSubscription = engine.State.Subscribe(new DurationObserver(duration =>
        {
            if (!disposed)
                dispatcher.Post(() =>
                {
                    if (!disposed)
                        Translations.SetDuration(duration);
                });
        }));
        ReportCurrentCue();
    }

    public async Task<string?> StartAsync(TranslationJobRequest request, bool? searchDecision)
    {
        if (lexicon.State == LexiconState.Preparing)
            await lexicon.WhenSettledAsync().ConfigureAwait(false);

        var completion = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        dispatcher.Post(() =>
        {
            if (disposed)
            {
                completion.SetResult(null);
                return;
            }
            completion.SetResult(Panel.Start(request, searchDecision));
        });
        return await completion.Task.ConfigureAwait(false);
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        if (subtitles is not null)
        {
            subtitles.PropertyChanged -= OnSubtitlesChanged;
            subtitles = null;
        }
        stateSubscription?.Dispose();
        stateSubscription = null;
        ModelChoice.Dispose();
        Panel.Dispose();
        Reference.Dispose();
        Translations.Dispose();
    }

    private void OnSubtitlesChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PlayerSubtitles.CurrentListIndex) or nameof(PlayerSubtitles.SelectedTrack))
            ReportCurrentCue();
    }

    private void ReportCurrentCue()
    {
        if (disposed || subtitles is not { } target)
            return;
        Panel.SetCurrentCue(target.CurrentListIndex);
        if (target.CurrentListIndex is { } cueIdx && Translations.Key is { } key &&
            (key != lastReportedTrack || lastReportedCue is null || Math.Abs(cueIdx - lastReportedCue.Value) > 1))
        {
            lastReportedTrack = key;
            lastReportedCue = cueIdx;
            queue.UpdatePosition(key, cueIdx);
        }
    }

    private sealed class DurationObserver(Action<TimeSpan> onDuration) : IObserver<PlaybackState>
    {
        private TimeSpan last = TimeSpan.MinValue;

        public void OnCompleted() { }
        public void OnError(Exception error) { }

        public void OnNext(PlaybackState value)
        {
            if (value.Duration is not { } duration || duration == last)
                return;
            last = duration;
            onDuration(duration);
        }
    }
}
