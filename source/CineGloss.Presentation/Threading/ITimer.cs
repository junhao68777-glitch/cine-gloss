namespace CineGloss.Presentation.Threading;

public interface ITimer : IDisposable
{
    event EventHandler? Tick;
    bool IsRunning { get; }
    void Start();
    void Stop();
}

public interface ITimerFactory
{
    ITimer Create(TimeSpan interval, bool repeating);
}
