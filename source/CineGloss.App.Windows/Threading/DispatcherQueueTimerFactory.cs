using CineGloss.Presentation.Threading;
using Microsoft.UI.Dispatching;
using ITimer = CineGloss.Presentation.Threading.ITimer;

namespace CineGloss.App.Windows.Threading;

internal sealed class DispatcherQueueTimerFactory(DispatcherQueue queue) : ITimerFactory
{
    public ITimer Create(TimeSpan interval, bool repeating)
    {
        var timer = queue.CreateTimer();
        timer.Interval = interval;
        timer.IsRepeating = repeating;
        return new Timer(timer);
    }

    private sealed class Timer : ITimer
    {
        private readonly DispatcherQueueTimer timer;

        public Timer(DispatcherQueueTimer timer)
        {
            this.timer = timer;
            timer.Tick += OnTick;
        }

        public event EventHandler? Tick;
        public bool IsRunning => timer.IsRunning;
        public void Start() => timer.Start();
        public void Stop() => timer.Stop();
        private void OnTick(DispatcherQueueTimer sender, object args) => Tick?.Invoke(this, EventArgs.Empty);

        public void Dispose()
        {
            Stop();
            timer.Tick -= OnTick;
        }
    }
}
