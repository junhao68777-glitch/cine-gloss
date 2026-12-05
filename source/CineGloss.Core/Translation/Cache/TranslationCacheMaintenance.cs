using CineGloss.Core.Translation.Queue;

namespace CineGloss.Core.Translation.Cache;

public sealed record CachedVideo(
    string MediaId,
    string TrackId,
    string TrackLabel,
    string Title,
    string? SeriesTitle,
    int? Season,
    int? Episode,
    string SourceHash,
    DateTimeOffset LastTranslatedUtc)
{
    public TranslationJobKey Key => new(MediaId, TrackId);
}

public sealed record CacheTotals(int VideoCount, long Bytes);

public sealed record GlossaryUse(string SeriesKey, string? SeriesTitle, int OtherEpisodeCount);

public sealed record CacheDeletionPlan(
    CachedVideo Video,
    IReadOnlyList<CachedVideo> SharedWith,
    IReadOnlyList<GlossaryUse> Glossaries);

public sealed record CacheDeletionResult(int Revisions, int Videos, int Glossaries);

public interface ITranslationCacheMaintenance
{
    IReadOnlyList<CachedVideo> ListVideos();
    CacheTotals Totals();
    CacheDeletionPlan? Plan(TranslationJobKey key);
    CacheDeletionResult Delete(TranslationJobKey key, bool deleteUnusedGlossaries);
}
