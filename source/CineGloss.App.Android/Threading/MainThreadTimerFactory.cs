using Android.OS;
using CineGloss.Presentation.Threading;
using ITimer = CineGloss.Presentation.Threading.ITimer;

namespace CineGloss.App.Android.Threading;

internal sealed class MainThreadTimerFactory : ITimerFactory, IDisposable
{
    private readonly Handler handler = new(Looper.MainLooper!);

    public ITimer Create(TimeSpan interval, bool repeating)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(interval, TimeSpan.Zero);
        return new Timer(handler, (long)Math.Ceiling(interval.TotalMilliseconds), repeating);
    }

    public void Dispose() => handler.Dispose();

    private sealed class Timer(Handler handler, long delayMilliseconds, bool repeating) : ITimer
    {
        private readonly object gate = new();
        private ScheduledTick? pendingTick;
        private bool disposed;

        public event EventHandler? Tick;

        public bool IsRunning
        {
            get { lock (gate) return pendingTick is not null; }
        }

        public void Start()
        {
            lock (gate)
            {
                ObjectDisposedException.ThrowIf(disposed, this);
                CancelPendingTick();
                Schedule(new ScheduledTick(this));
            }
        }

        public void Stop()
        {
            lock (gate)
                CancelPendingTick();
        }

        public void Dispose()
        {
            lock (gate)
            {
                disposed = true;
                CancelPendingTick();
                Tick = null;
            }
        }

        private void OnTick(ScheduledTick tick)
        {
            lock (gate)
            {
                if (pendingTick != tick)
                    return;

                if (!repeating)
                    pendingTick = null;

                Tick?.Invoke(this, EventArgs.Empty);

                if (repeating && pendingTick == tick)
                    Schedule(tick);
            }
        }

        private void Schedule(ScheduledTick tick)
        {
            pendingTick = handler.PostDelayed(tick, delayMilliseconds) ? tick : null;
        }

        private void CancelPendingTick()
        {
            if (pendingTick is not { } tick)
                return;

            pendingTick = null;
            handler.RemoveCallbacks(tick);
        }

        private sealed class ScheduledTick(Timer timer) : Java.Lang.Object, Java.Lang.IRunnable
        {
            public void Run() => timer.OnTick(this);
        }
    }
}
