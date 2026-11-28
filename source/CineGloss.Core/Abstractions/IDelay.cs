namespace CineGloss.Core.Abstractions;

public interface IDelay
{
    Task DelayAsync(TimeSpan delay, CancellationToken ct);
}
