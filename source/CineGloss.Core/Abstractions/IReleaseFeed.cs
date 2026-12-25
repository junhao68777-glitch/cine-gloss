using CineGloss.Core.Updates;

namespace CineGloss.Core.Abstractions;

public interface IReleaseFeed
{
    Task<IReadOnlyList<ReleaseInfo>> GetAsync(CancellationToken ct);
}
