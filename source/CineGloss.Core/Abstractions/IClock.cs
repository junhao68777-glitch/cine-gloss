namespace CineGloss.Core.Abstractions;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
