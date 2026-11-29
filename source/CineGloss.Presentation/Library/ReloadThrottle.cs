using CineGloss.Presentation.Threading;

namespace CineGloss.Presentation.Library;

public sealed class ReloadThrottle : IDisposable
{
    private readonly CineGloss.Presentation.Threading.ITimer timer;
    private readonly Action reload;
    private bool pending;
    private bool disposed;

    public ReloadThrottle(ITimerFactory timers, TimeSpan interval, Action reload)
    {
        this.reload = reload;
        timer = timers.Create(interval, repeating: false);
        timer.Tick += OnTick;
    }

    public void Request()
    {
        if (disposed)
            return;
        pending = true;
        if (!timer.IsRunning)
            timer.Start();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        timer.Stop();
        if (disposed || !pending)
            return;
        pending = false;
        reload();
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        timer.Tick -= OnTick;
        timer.Stop();
        timer.Dispose();
    }
}
