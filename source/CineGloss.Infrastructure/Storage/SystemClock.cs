using CineGloss.Core.Abstractions;

namespace CineGloss.Infrastructure.Storage;

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
