using CineGloss.Core.Translation;

namespace CineGloss.Core.SeriesContext;

public sealed record SeriesContextSources(bool UsedSearch, int SearchResults);

public sealed record SeriesContextRecord(string SeriesKey, int Revision, bool IsReady, string Background,
    IReadOnlyList<GlossaryEntry> Glossary, SeriesContextSources Sources, DateTimeOffset CreatedUtc);

public interface ISeriesContextStore
{
    SeriesContextRecord? LatestReady(string seriesKey);
    SeriesContextRecord? Latest(string seriesKey);
    SeriesContextRecord? Find(string seriesKey, int revision);
    SeriesContextRecord Save(string seriesKey, bool isReady, string background, IReadOnlyList<GlossaryEntry> glossary,
        SeriesContextSources sources, DateTimeOffset now);
}
