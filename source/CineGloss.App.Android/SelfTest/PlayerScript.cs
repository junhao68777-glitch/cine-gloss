#if CINEGLOSS_SELFTEST
using Android.Views;
using CineGloss.App.Android.Playback;
using CineGloss.App.Android.Player;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Input;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Player.Lookup;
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

    public static async Task RunLookupAsync(PlayerHost host, IUiDispatcher dispatcher, IAppLog log, CancellationToken ct)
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
        if (model?.Subtitles is not { } subs || model.Lookup is not { } lookup || engine is null)
            return;

        if (!await WaitUntilAsync(() =>
                ct.IsCancellationRequested ||
                (subs.Status == SubtitleLoadStatus.Ready &&
                 lookup.Availability == LexiconAvailability.Ready &&
                 PlayerActivity.CurrentInstance is not null),
                60_000, ct))
        {
            log.Write("lookup.taps", "hit=0 total=0 reason=not_ready");
            return;
        }
        if (ct.IsCancellationRequested || subs.Timeline is not { Cues.Count: > 0 } timeline)
            return;

        var activity = PlayerActivity.CurrentInstance!;
        dispatcher.Post(() =>
        {
            engine.SetPaused(true);
            activity.HideControlsForSelfTest();
        });
        await Task.Delay(300, ct);

        var targets = new List<(Cue Cue, int WordIndex)>();
        foreach (var item in subs.ListItems)
        {
            if (item.CueIndex < 0 || item.CueIndex >= timeline.Cues.Count)
                continue;
            var lineLookup = lookup.ForLine(item.Line);
            if (lineLookup is null)
                continue;
            foreach (var unit in lineLookup.Analysis.Units)
            {
                if (unit.Lookup is not null)
                    targets.Add((timeline.Cues[item.CueIndex], unit.FirstWord));
                if (targets.Count >= 20)
                    break;
            }
            if (targets.Count >= 20)
                break;
        }

        var density = activity.Resources?.DisplayMetrics?.Density ?? 1f;
        var hits = 0;
        var xFractions = new[] { 0.1f, 0.5f, 0.9f };
        for (var i = 0; i < targets.Count; i++)
        {
            if (ct.IsCancellationRequested || PlayerActivity.CurrentInstance != activity)
                break;

            var (cue, wordIndex) = targets[i];
            var isPortrait = !activity.IsLandscapeForSelfTest;
            var betweenCues = isPortrait && i >= 10;
            var seekTarget = betweenCues ? cue.End + TimeSpan.FromMilliseconds(150) : cue.Start + TimeSpan.FromMilliseconds(150);
            if (betweenCues && cue.Index + 1 < timeline.Cues.Count && seekTarget >= timeline.Cues[cue.Index + 1].Start)
                seekTarget = cue.End;

            dispatcher.Post(() =>
            {
                lookup.CloseCard();
                engine.Seek(seekTarget);
                engine.SetPaused(true);
                activity.HideControlsForSelfTest();
            });
            await Task.Delay(350, ct);

            CursorBox? box = null;
            var boxReady = new TaskCompletionSource<CursorBox?>(TaskCreationOptions.RunContinuationsAsynchronously);
            dispatcher.Post(() => boxReady.TrySetResult(activity.GetWordBoxForSelfTest(new WordRef(cue.Index, wordIndex))));
            box = await boxReady.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            if (box is not { } b || b.Right <= b.Left || b.Bottom <= b.Top)
            {
                log.Write("lookup.tap", FormattableString.Invariant($"index={i} hit=false reason=no_box"));
                continue;
            }

            var tapX = (float)(b.Left + (b.Right - b.Left) * xFractions[i % xFractions.Length]);
            var tapY = wordIndex == 0 && (i / 3) % 2 == 1
                ? (float)(b.Top - 10 * density)
                : (float)((b.Top + b.Bottom) * 0.5);

            var now = global::Android.OS.SystemClock.UptimeMillis();
            var down = MotionEvent.Obtain(now, now, MotionEventActions.Down, tapX, tapY, 0)!;
            var up = MotionEvent.Obtain(now, now + 40, MotionEventActions.Up, tapX, tapY, 0)!;
            dispatcher.Post(() =>
            {
                try
                {
                    activity.Window?.DecorView?.DispatchTouchEvent(down);
                    activity.Window?.DecorView?.DispatchTouchEvent(up);
                }
                finally
                {
                    down.Recycle();
                    up.Recycle();
                }
            });

            var hit = await WaitUntilAsync(() =>
                lookup.Card is { Span: var span } &&
                span.CueIndex == cue.Index &&
                wordIndex >= span.FirstWord &&
                wordIndex <= span.LastWord, 1500, ct);

            if (hit)
                hits++;
            log.Write("lookup.tap", FormattableString.Invariant($"index={i} hit={(hit ? "true" : "false")}"));
            dispatcher.Post(() => lookup.CloseCard());
            await Task.Delay(80, ct);
        }

        log.Write("lookup.taps", FormattableString.Invariant($"hit={hits} total={targets.Count}"));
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
