using System.Globalization;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.Translation.Queue;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Library;

public sealed class PosterWallViewModel(
    MediaKind kind,
    ILibraryRepository library,
    LibraryImages images,
    Func<string, VideoTranslationStatus> statusOf) : ObservableObject
{
    private static readonly StringComparer ChineseComparer =
        StringComparer.Create(CultureInfo.GetCultureInfo("zh-CN"), ignoreCase: true);

    private List<LibraryTitleSummary> raw = [];
    private PosterSort sort = PosterSort.AddedTime;
    private IReadOnlyList<PosterCardItem> items = [];

    public PosterSort Sort
    {
        get => sort;
        set
        {
            if (SetProperty(ref sort, value))
                ApplySort();
        }
    }

    public IReadOnlyList<PosterCardItem> Items
    {
        get => items;
        private set => SetProperty(ref items, value);
    }

    public void Reload()
    {
        raw = [.. library.ListTitles(kind)];
        ApplySort();
    }

    private void ApplySort()
    {
        IEnumerable<LibraryTitleSummary> ordered = sort switch
        {
            PosterSort.Title => raw.OrderBy(t => t.Title, ChineseComparer).ThenByDescending(t => t.AddedUtc),
            PosterSort.Year => raw.OrderByDescending(t => EffectiveYear(t).HasValue)
                .ThenByDescending(t => EffectiveYear(t) ?? int.MinValue)
                .ThenByDescending(t => t.AddedUtc),
            PosterSort.Rating => raw.OrderByDescending(t => t.Rating.HasValue)
                .ThenByDescending(t => t.Rating ?? double.MinValue)
                .ThenByDescending(t => t.AddedUtc),
            _ => raw.OrderByDescending(t => t.AddedUtc).ThenByDescending(t => t.Id)
        };

        Items = ordered.Select(summary => ToCard(summary, library, images, statusOf)).ToArray();
    }

    internal static PosterCardItem ToCard(
        LibraryTitleSummary summary,
        ILibraryRepository library,
        LibraryImages images,
        Func<string, VideoTranslationStatus> statusOf)
    {
        var subtitle = FormatSubtitle(summary);
        var ratingText = summary.Rating is { } r
            ? r.ToString("0.0", CultureInfo.InvariantCulture)
            : null;
        var detail = library.GetTitle(summary.Id);
        var statuses = detail is null
            ? []
            : detail.Files.Select(f => statusOf(f.MediaId));
        var status = summary.Kind == MediaKind.Tv
            ? TitleStatus.ForShow(statuses)
            : TitleStatus.ForMovie(statuses);

        return new PosterCardItem(summary.Id, summary.Title, subtitle, images.Poster(summary), status, ratingText);
    }

    internal static string FormatSubtitle(LibraryTitleSummary summary)
    {
        if (!summary.IsMatched)
            return "未匹配资料";
        if (!string.IsNullOrWhiteSpace(summary.ReleaseDate))
            return summary.ReleaseDate;
        if (summary.Year is { } year)
            return year.ToString(CultureInfo.InvariantCulture);
        return string.Empty;
    }

    private static int? EffectiveYear(LibraryTitleSummary summary)
    {
        if (summary.ReleaseDate is { Length: >= 4 } date &&
            int.TryParse(date.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
            return parsed;
        return summary.Year;
    }
}
