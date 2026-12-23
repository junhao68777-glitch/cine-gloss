using Android.Content;
using CineGloss.Core.Abstractions;
using CineGloss.Core.MediaServers;
using CineGloss.Infrastructure.MediaServers;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Threading;

namespace CineGloss.App.Android.Playback;

internal sealed class PlayerHost(Context context, IUiDispatcher dispatcher, ITimerFactory timers, IAppLog log,
    IWatchHistoryRepository history, ISettingsStore settings, IClock clock, IPlaybackReporter reporter)
{
    private EventHandler<ServerNotice>? noticeHandler;
    private CancellationTokenSource? openCts;

    public PlayerViewModel? Current { get; private set; }
    public Media3PlaybackEngine? Engine { get; private set; }
    public PlayerSession? Session { get; private set; }
    public Task Opening { get; private set; } = Task.CompletedTask;

    public Task BeginAsync(PlayerSession session) => OnMainThreadAsync(async () =>
    {
        await CloseCurrentAsync();
        var engine = new Media3PlaybackEngine(context, dispatcher, timers, log);
        Engine = engine;
        try
        {
            var remote = session.Source as ServerVideoSource;
            var reconnect = remote is null ? null
                : new ServerReconnectMonitor(ct => remote.Client.PingAsync(remote.Connection, ct), timers, clock);
            var tracker = new WatchProgressTracker(session.MediaId, history, settings, clock, timers,
                remote is null ? null : reporter);
            var viewModel = new PlayerViewModel(session, engine, dispatcher, timers, tracker, reconnect: reconnect);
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
            Current = viewModel;
            var openTask = RunOpenAsync(viewModel, cts);
            Opening = openTask;
            _ = openTask.ContinueWith(static t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
        }
        catch
        {
            if (Engine == engine)
                await CloseCurrentAsync();
            throw;
        }
    });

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

    public Task CloseAsync() => OnMainThreadAsync(CloseCurrentAsync);

    private async Task CloseCurrentAsync()
    {
        if (openCts is { } cts)
        {
            openCts = null;
            cts.Cancel();
        }
        var viewModel = Current;
        var engine = Engine;
        if (noticeHandler is not null)
        {
            reporter.Notice -= noticeHandler;
            noticeHandler = null;
        }
        Current = null;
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
