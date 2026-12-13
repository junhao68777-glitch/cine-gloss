using System.Globalization;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Translation.Queue;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Library;

public sealed class PosterWallViewModel(
    MediaKind kind,
    ILibraryRepository library,
    LibraryImages images,
    Func<string, VideoTranslationStatus> statusOf,
    MediaServerStates? states = null) : ObservableObject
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

        Items = ordered.Select(summary => ToCard(summary, library, images, statusOf, states)).ToArray();
    }

    internal static PosterCardItem ToCard(
        LibraryTitleSummary summary,
        ILibraryRepository library,
        LibraryImages images,
        Func<string, VideoTranslationStatus> statusOf,
        MediaServerStates? states)
    {
        var subtitle = FormatSubtitle(summary);
        var ratingText = summary.Rating is { } r
            ? r.ToString("0.0", CultureInfo.InvariantCulture)
            : null;
        var detail = library.GetTitle(summary.Id);
        var offline = summary.IsServerOnly && detail is { Files.Count: > 0 } &&
            detail.Files.All(file => file.ServerId is { } id && states?.Find(id)?.State is ServerState.Offline or ServerState.Expired);
        var statuses = detail is null
            ? []
            : detail.Files.Select(f => statusOf(f.MediaId));
        var status = summary.Kind == MediaKind.Tv
            ? TitleStatus.ForShow(statuses)
            : TitleStatus.ForMovie(statuses);

        return new PosterCardItem(summary.Id, summary.Title, subtitle, images.Poster(summary), status, ratingText) { IsOffline = offline };
    }

    /// <summary>"年份 · n 季" for shows, "年份 · 时长" for movies (UX-BRW-02); parts without data are left out.</summary>
    public static string FormatSubtitle(LibraryTitleSummary summary)
    {
        if (!summary.IsMatched && !summary.IsServerOnly)
            return "未匹配资料";
        var parts = new List<string>(2);
        if (EffectiveYear(summary) is { } year)
            parts.Add(year.ToString(CultureInfo.InvariantCulture));
        if (summary.Kind == MediaKind.Tv)
        {
            var seasons = summary.SeasonCount ?? summary.Seasons.Count;
            if (seasons > 0)
                parts.Add(string.Create(CultureInfo.InvariantCulture, $"{seasons} 季"));
        }
        else if (summary.RuntimeMinutes is > 0 and var minutes)
        {
            parts.Add(TitleDetailViewModel.FormatDuration(minutes));
        }
        return string.Join(" · ", parts);
    }

    internal static int? EffectiveYear(LibraryTitleSummary summary)
    {
        if (summary.ReleaseDate is { Length: >= 4 } date &&
            int.TryParse(date.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
            return parsed;
        return summary.Year;
    }
}
