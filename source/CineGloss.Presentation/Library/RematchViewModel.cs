using System.Globalization;
using CineGloss.Core.Library;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Library;

public sealed record CandidateItem(MetadataCandidate Candidate, string Title, string Detail, string? ThumbnailUrl);

public sealed class RematchViewModel(
    long titleId,
    MediaKind kind,
    string initialQuery,
    IMetadataService metadata) : ObservableObject
{
    private const string ThumbBase = "https://image.tmdb.org/t/p/w92";

    private string query = initialQuery;
    private IReadOnlyList<CandidateItem> results = [];
    private string statusText = metadata.IsConfigured ? string.Empty : "还没有配置 TMDB Key";

    public bool IsConfigured => metadata.IsConfigured;

    public string Query
    {
        get => query;
        set => SetProperty(ref query, value);
    }

    public IReadOnlyList<CandidateItem> Results
    {
        get => results;
        private set => SetProperty(ref results, value);
    }

    public string StatusText
    {
        get => statusText;
        private set => SetProperty(ref statusText, value);
    }

    public async Task SearchAsync(CancellationToken ct = default)
    {
        if (!metadata.IsConfigured)
        {
            Results = [];
            StatusText = "还没有配置 TMDB Key";
            return;
        }

        var trimmed = (Query ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            Results = [];
            StatusText = string.Empty;
            return;
        }

        StatusText = "正在搜索…";
        try
        {
            var found = await metadata.SearchCandidatesAsync(kind, trimmed, ct);
            var kindText = kind == MediaKind.Tv ? "电视剧" : "电影";
            Results = found
                .Select(c =>
                {
                    var detail = c.Year is { } y
                        ? string.Create(CultureInfo.InvariantCulture, $"{y} · {kindText}")
                        : kindText;
                    var thumb = string.IsNullOrWhiteSpace(c.PosterPath)
                        ? null
                        : $"{ThumbBase}{(c.PosterPath.StartsWith('/') ? c.PosterPath : "/" + c.PosterPath)}";
                    return new CandidateItem(c, c.Title, detail, thumb);
                })
                .ToArray();
            StatusText = Results.Count == 0 ? "没有找到结果" : string.Empty;
        }
        catch (MetadataException)
        {
            Results = [];
            StatusText = "无法连接 TMDB";
        }
    }

    public async Task<bool> ChooseAsync(CandidateItem item, CancellationToken ct = default)
    {
        try
        {
            await metadata.RematchAsync(titleId, item.Candidate, ct);
            return true;
        }
        catch (MetadataException)
        {
            StatusText = "无法连接 TMDB";
            return false;
        }
    }
}
