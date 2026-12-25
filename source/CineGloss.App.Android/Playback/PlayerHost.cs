using System.Diagnostics;
using Android.Content;
using CineGloss.App.Android.Lexicon;
using CineGloss.Core.Abstractions;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Core.Translation.Tracing;
using CineGloss.Infrastructure.MediaServers;
using CineGloss.Infrastructure.Subtitles;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Player.Lookup;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Threading;

namespace CineGloss.App.Android.Playback;

internal sealed class PlayerHost(Context context, IUiDispatcher dispatcher, ITimerFactory timers, IAppLog log,
    IWatchHistoryRepository history, ISettingsStore settings, IClock clock, IPlaybackReporter reporter,
    ISubtitleSourceFactory subtitleSources, SubtitleLoader subtitleLoader, ISubtitleChoiceRepository subtitleChoices,
    AndroidLexicon lexicon, TranslationQueue translationQueue, IMediaItemRepository mediaItems,
    IReferenceChoiceRepository referenceChoices, IModelCatalog modelCatalog, IRequestTraceStore traceStore)
{
    private EventHandler<ServerNotice>? noticeHandler;
    private EventHandler? lexiconHandler;
    private CancellationTokenSource? openCts;
    private CancellationTokenSource? originCts;

    public PlayerViewModel? Current { get; private set; }
    public Media3PlaybackEngine? Engine { get; private set; }
    public PlayerSession? Session { get; private set; }
    public PlayerTranslationSession? Translation { get; private set; }
    public SubtitleAutoRetry? SubtitleRetry { get; private set; }
    public string? WatchingMediaId { get; set; }
    public Task Opening { get; private set; } = Task.CompletedTask;
    public bool IsOpen { get; private set; }
    public event EventHandler? OpenChanged;

    public Task BeginAsync(PlayerSession session) => OnMainThreadAsync(async () =>
    {
        SetOpen(true);
        await CloseCurrentAsync();
        var engine = new Media3PlaybackEngine(context, dispatcher, timers, log);
        Engine = engine;
        try
        {
            var remote = session.Source as ServerVideoSource;
            Func<CancellationToken, Task>? ping = remote is null ? null
                : ct => remote.Client.PingAsync(remote.Connection, ct);
            var reconnect = ping is null ? null : new ServerReconnectMonitor(ping, timers, clock);
            var tracker = new WatchProgressTracker(session.MediaId, history, settings, clock, timers,
                remote is null ? null : reporter);
            var subtitleSource = subtitleSources.Create(session.Source, session.MediaId);
            var watch = Stopwatch.StartNew();
            var translation = new PlayerTranslationSession(session, translationQueue, dispatcher, mediaItems,
                referenceChoices, settings, modelCatalog, traceStore, lexicon);
            var subtitles = new PlayerSubtitles(session, subtitleSource, subtitleLoader, engine, dispatcher, log,
                subtitleChoices, settings, timers, () => watch.Elapsed,
                translation.Translations, translation.Reveal, translation.Reference);
            translation.Attach(subtitles, engine);
            var lookup = new PlayerLookup(lexicon.Lexicon, settings, engine, timers,
                translation.Translations.ResultFor, () => translation.Translations.Glossary,
                lexiconPending: lexicon.State == LexiconState.Preparing);
            var retry = ping is null ? null : new SubtitleAutoRetry(subtitles, ping, timers);
            var viewModel = new PlayerViewModel(session, engine, dispatcher, timers, tracker, subtitles, lookup, reconnect: reconnect);
            lexiconHandler = (_, _) =>
            {
                if (Current == viewModel && lexicon.State != LexiconState.Preparing)
                    lookup.SetLexicon(lexicon.Lexicon, lexicon.UnavailableText);
            };
            lexicon.Changed += lexiconHandler;
            if (remote is not null)
            {
                noticeHandler = (_, notice) =>
                {
                    if (notice.ServerRowId == remote.Media.ServerRowId)
                        dispatcher.Post(() =>
                        {
                            if (Current == viewModel)
                                viewModel.Notice = notice;
                        });
                };
                reporter.Notice += noticeHandler;
            }
            var cts = new CancellationTokenSource();
            openCts = cts;
            Session = session;
            Translation = translation;
            Current = viewModel;
            SubtitleRetry = retry;
            subtitles.Start();
            var oCts = new CancellationTokenSource();
            originCts = oCts;
            _ = ReadOriginAsync(session.Source, engine, oCts);
            var openTask = RunOpenAsync(viewModel, cts);
            Opening = openTask;
            _ = openTask.ContinueWith(static t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
        }
        catch
        {
            if (Engine == engine)
            {
                await CloseCurrentAsync();
                SetOpen(false);
            }
            throw;
        }
    });

    private async Task ReadOriginAsync(IVideoSource source, Media3PlaybackEngine engine, CancellationTokenSource cts)
    {
        try
        {
            var container = source is ServerVideoSource remote
                ? EmbeddedSubtitleReader.FromServerContainer(remote.Media.Container)
                : EmbeddedSubtitleReader.FromExtension(Path.GetExtension(source.Identity.Path));
            Func<CancellationToken, ValueTask<Stream>> openRead = source is ServerVideoSource server
                ? token => server.OpenReadAsync(64 * 1024, token)
                : source.OpenReadAsync;
            var origin = await Task.Run(
                () => EmbeddedSubtitleReader.ReadStartTimeAsync(openRead, container, cts.Token).AsTask(),
                cts.Token).ConfigureAwait(false);
            dispatcher.Post(() =>
            {
                if (!cts.IsCancellationRequested && Engine == engine)
                {
                    engine.SetTimeOrigin(origin);
                    log.Write("playback.origin", FormattableString.Invariant($"ms={(long)Math.Round(origin.TotalMilliseconds)}"));
                }
            });
        }
        catch (System.OperationCanceledException) when (cts.IsCancellationRequested) { }
        catch (Exception error)
        {
            dispatcher.Post(() =>
            {
                if (!cts.IsCancellationRequested)
                    log.Write("playback.origin", $"failed={error.GetType().Name}");
            });
        }
        finally
        {
            dispatcher.Post(() =>
            {
                if (ReferenceEquals(originCts, cts))
                    originCts = null;
                cts.Dispose();
            });
        }
    }

    private async Task RunOpenAsync(PlayerViewModel viewModel, CancellationTokenSource cts)
    {
        try
        {
            await viewModel.OpenAsync(cts.Token);
        }
        finally
        {
            if (ReferenceEquals(openCts, cts))
                openCts = null;
            cts.Dispose();
        }
    }

    public Task CloseAsync() => OnMainThreadAsync(async () =>
    {
        await CloseCurrentAsync();
        if (Engine is null)
            SetOpen(false);
    });

    private void SetOpen(bool open)
    {
        if (IsOpen == open)
            return;
        IsOpen = open;
        OpenChanged?.Invoke(this, EventArgs.Empty);
    }

    private async Task CloseCurrentAsync()
    {
        if (openCts is { } cts)
        {
            openCts = null;
            cts.Cancel();
        }
        if (originCts is { } oCts)
        {
            originCts = null;
            oCts.Cancel();
        }
        var retry = SubtitleRetry;
        SubtitleRetry = null;
        retry?.Dispose();
        var viewModel = Current;
        var translation = Translation;
        var engine = Engine;
        if (noticeHandler is not null)
        {
            reporter.Notice -= noticeHandler;
            noticeHandler = null;
        }
        if (lexiconHandler is not null)
        {
            lexicon.Changed -= lexiconHandler;
            lexiconHandler = null;
        }
        Current = null;
        Translation = null;
        Engine = null;
        Session = null;
        Opening = Task.CompletedTask;
        try
        {
            if (viewModel is not null)
                await viewModel.DisposeAsync();
        }
        finally
        {
            translation?.Dispose();
            if (engine is not null)
                await engine.DisposeAsync();
        }
    }

    private Task OnMainThreadAsync(Func<Task> action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dispatcher.Post(async () =>
        {
            try
            {
                await action();
                completion.SetResult();
            }
            catch (OperationCanceledException)
            {
                completion.SetCanceled();
            }
            catch (Exception error)
            {
                completion.SetException(error);
            }
        });
        return completion.Task;
    }
}
