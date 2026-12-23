namespace CineGloss.Infrastructure.Subtitles;

public interface IRangePrefetch
{
    Task PrefetchSmallBlocksAsync(IReadOnlyList<long> offsets, int prefetchBlockSize, int maxConcurrency, CancellationToken ct);
    void ClearPrefetchedBlocks();
}
