#if CINEGLOSS_SELFTEST
using CineGloss.App.Android.Playback;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Input;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Threading;

namespace CineGloss.App.Android.SelfTest;

internal static class PlayerScript
{
    public static async Task RunNavAsync(PlayerHost host, IUiDispatcher dispatcher, IAppLog log, CancellationToken ct)
    {
        try
        {
            await host.Opening;
        }
        catch
        {
            return;
        }

        var model = host.Current;
        var engine = host.Engine;
        if (model?.Subtitles is not { } subs || engine is null)
            return;

        if (!await WaitUntilAsync(() => subs.Status != SubtitleLoadStatus.Loading || ct.IsCancellationRequested, 60_000, ct))
            return;
        if (ct.IsCancellationRequested || subs.Status != SubtitleLoadStatus.Ready || subs.Timeline is not { Cues.Count: > 10 } timeline)
        {
            log.Write("player.nav", "result=no_cues");
            return;
        }

        for (var i = 0; i < 5; i++)
        {
            if (ct.IsCancellationRequested) return;
            var target = CueNavigation.Next(timeline, subs.Position);
            if (target is null) break;
            dispatcher.Post(() => model.Handle(new InputCommand(InputAction.NextCue)));
            await LogJumpAsync(engine, log, target.Start, ct);
        }

        for (var i = 0; i < 3; i++)
        {
            if (ct.IsCancellationRequested) return;
            var target = CueNavigation.Previous(timeline, subs.Position);
            if (target is null) break;
            dispatcher.Post(() => model.Handle(new InputCommand(InputAction.PreviousCue)));
            await LogJumpAsync(engine, log, target.Start, ct);
        }

        if (ct.IsCancellationRequested) return;
        var cue10 = timeline.Cues[9];
        dispatcher.Post(() => model.JumpToCue(cue10.Index));
        await LogJumpAsync(engine, log, cue10.Start, ct);

        if (ct.IsCancellationRequested) return;
        var cue11 = timeline.Cues[10];
        var loopsDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var count = 0;
        void OnLoop(TimeSpan end, TimeSpan actual)
        {
            var lateMs = (long)Math.Round((actual - end).TotalMilliseconds);
            log.Write("player.loop", FormattableString.Invariant($"end_ms={(long)Math.Round(end.TotalMilliseconds)} late_ms={lateMs}"));
            if (Interlocked.Increment(ref count) >= 20)
                loopsDone.TrySetResult();
        }

        engine.LoopReached += OnLoop;
        try
        {
            dispatcher.Post(() =>
            {
                model.JumpToCue(cue11.Index);
                if (!subs.IsLooping)
                    model.Handle(new InputCommand(InputAction.ToggleCueLoop));
                engine.SetPaused(false);
            });
            await using (ct.Register(() => loopsDone.TrySetCanceled(ct)))
                await loopsDone.Task.WaitAsync(TimeSpan.FromMinutes(3), ct);
        }
        catch (OperationCanceledException) { }
        catch (TimeoutException)
        {
            log.Write("player.loop", FormattableString.Invariant($"timeout=true count={count}"));
        }
        finally
        {
            engine.LoopReached -= OnLoop;
        }
    }

    private static async Task LogJumpAsync(Media3PlaybackEngine engine, IAppLog log, TimeSpan target, CancellationToken ct)
    {
        await Task.Delay(120, ct);
        await WaitUntilAsync(() => !engine.CurrentState.IsBuffering || ct.IsCancellationRequested, 10_000, ct);
        var posMs = (long)Math.Round(engine.CurrentState.Position.TotalMilliseconds);
        var targetMs = (long)Math.Round(target.TotalMilliseconds);
        log.Write("player.nav", FormattableString.Invariant($"target_ms={targetMs} position_ms={posMs}"));
    }

    private static async Task<bool> WaitUntilAsync(Func<bool> predicate, int timeoutMs, CancellationToken ct)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        while (Environment.TickCount64 < deadline && !ct.IsCancellationRequested)
        {
            if (predicate())
                return true;
            await Task.Delay(50, ct);
        }
        return predicate();
    }
}
#endif
