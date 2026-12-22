using Android.Content;
using CineGloss.Core.Abstractions;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Threading;

namespace CineGloss.App.Android.Playback;

internal sealed class PlayerHost(Context context, IUiDispatcher dispatcher, ITimerFactory timers, IAppLog log)
{
    public PlayerViewModel? Current { get; private set; }
    public Media3PlaybackEngine? Engine { get; private set; }
    public PlayerSession? Session { get; private set; }

    public Task OpenAsync(PlayerSession session) => OnMainThreadAsync(async () =>
    {
        await CloseCurrentAsync();
        var engine = new Media3PlaybackEngine(context, dispatcher, timers, log);
        Engine = engine;
        try
        {
            var viewModel = new PlayerViewModel(session, engine, dispatcher, timers);
            Session = session;
            Current = viewModel;
            await viewModel.OpenAsync(CancellationToken.None);
        }
        catch
        {
            if (Engine == engine)
                await CloseCurrentAsync();
            throw;
        }
    });

    public Task CloseAsync() => OnMainThreadAsync(CloseCurrentAsync);

    private async Task CloseCurrentAsync()
    {
        var viewModel = Current;
        var engine = Engine;
        Current = null;
        Engine = null;
        Session = null;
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
