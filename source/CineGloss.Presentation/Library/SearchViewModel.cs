using System.Globalization;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Library;

public sealed record SearchResultItem(long TitleId, string Title, string Detail, string? ImagePath)
{
    /// <summary>Original title shown faint after the Chinese one; null when it is the same.</summary>
    public string? OriginalTitle { get; init; }
}

public sealed class SearchViewModel(ILibraryRepository library, LibraryImages images) : ObservableObject
{
    private const int DefaultLimit = 20;

    private string query = string.Empty;
    private IReadOnlyList<SearchResultItem> results = [];
    private string statusText = string.Empty;

    public string Query
    {
        get => query;
        set
        {
            var next = value ?? string.Empty;
            if (!SetProperty(ref query, next))
                return;
            RunSearch();
        }
    }

    public IReadOnlyList<SearchResultItem> Results
    {
        get => results;
        private set => SetProperty(ref results, value);
    }

    public string StatusText
    {
        get => statusText;
        private set => SetProperty(ref statusText, value);
    }

    /// <summary>Searches again with the same words, after the library changed.</summary>
    public void Refresh() => RunSearch();

    private void RunSearch()
    {
        var trimmed = query.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            Results = [];
            StatusText = string.Empty;
            return;
        }

        var found = library.Search(trimmed, DefaultLimit);
        Results = found.Select(ToItem).ToArray();
        StatusText = Results.Count == 0 ? "没有找到" : string.Empty;
    }

    private SearchResultItem ToItem(LibraryTitleSummary summary)
    {
        var kindText = summary.Kind == MediaKind.Tv ? "电视剧" : "电影";
        var year = ResolveYear(summary);
        var detail = year is { } y
            ? string.Create(CultureInfo.InvariantCulture, $"{kindText} · {y}")
            : kindText;
        var original = string.IsNullOrWhiteSpace(summary.OriginalTitle) ||
                       string.Equals(summary.OriginalTitle, summary.Title, StringComparison.OrdinalIgnoreCase)
            ? null
            : summary.OriginalTitle;
        return new SearchResultItem(summary.Id, summary.Title, detail, images.Poster(summary)) { OriginalTitle = original };
    }

    private static int? ResolveYear(LibraryTitleSummary summary)
    {
        if (summary.Year is { } year)
            return year;
        if (summary.ReleaseDate is { Length: >= 4 } date &&
            int.TryParse(date.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
            return parsed;
        return null;
    }
}
