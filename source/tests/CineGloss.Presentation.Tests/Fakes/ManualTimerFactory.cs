using CineGloss.Presentation.Threading;
using ITimer = CineGloss.Presentation.Threading.ITimer;

namespace CineGloss.Presentation.Tests.Fakes;

internal sealed class ManualTimerFactory : ITimerFactory
{
    private readonly List<ManualTimer> timers = [];
    private TimeSpan now;

    public ITimer Create(TimeSpan interval, bool repeating)
    {
        var timer = new ManualTimer(this, interval, repeating);
        timers.Add(timer);
        return timer;
    }

    public void Advance(TimeSpan elapsed)
    {
        var until = now + elapsed;
        while (timers.Where(timer => timer.Due <= until).MinBy(timer => timer.Due) is { Due: { } due } timer)
        {
            now = due;
            timer.Fire();
        }
        now = until;
    }

    private sealed class ManualTimer(ManualTimerFactory factory, TimeSpan interval, bool repeating) : ITimer
    {
        public TimeSpan? Due { get; private set; }
        public bool IsRunning => Due.HasValue;
        public event EventHandler? Tick;
        public void Start() => Due ??= factory.now + interval;
        public void Stop() => Due = null;
        public void Fire()
        {
            Due = repeating ? factory.now + interval : null;
            Tick?.Invoke(this, EventArgs.Empty);
        }
        public void Dispose()
        {
            Stop();
            factory.timers.Remove(this);
        }
    }
}
