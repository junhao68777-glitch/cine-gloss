using CineGloss.Core.Abstractions;

namespace CineGloss.Infrastructure.Threading;

public sealed class TaskDelay : IDelay
{
    public Task DelayAsync(TimeSpan delay, CancellationToken ct) => Task.Delay(delay, ct);
}
