namespace CineGloss.Core.SeriesContext;

public sealed record SearchHit(string Title, string Url, string Snippet);

public interface ISearchProvider
{
    Task<IReadOnlyList<SearchHit>> SearchAsync(string query, int maxResults, CancellationToken ct);
}
