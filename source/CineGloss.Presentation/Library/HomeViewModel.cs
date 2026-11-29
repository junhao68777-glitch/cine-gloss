using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Text;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Library;

public sealed class HomeViewModel(
    ILibraryRepository library,
    IWatchHistoryRepository history,
    IMediaItemRepository items,
    LibraryImages images,
    Func<string, VideoTranslationStatus> statusOf,
    Func<string, bool> fileExists,
    TimeZoneInfo timeZone) : ObservableObject
{
    private const int RowLimit = 20;

    private bool isLibraryEmpty = true;
    private IReadOnlyList<WideCardItem> continueWatching = [];
    private IReadOnlyList<PosterCardItem> recentMovies = [];
    private IReadOnlyList<PosterCardItem> recentShows = [];

    public bool IsLibraryEmpty
    {
        get => isLibraryEmpty;
        private set => SetProperty(ref isLibraryEmpty, value);
    }

    public IReadOnlyList<WideCardItem> ContinueWatching
    {
        get => continueWatching;
        private set => SetProperty(ref continueWatching, value);
    }

    public IReadOnlyList<PosterCardItem> RecentMovies
    {
        get => recentMovies;
        private set => SetProperty(ref recentMovies, value);
    }

    public IReadOnlyList<PosterCardItem> RecentShows
    {
        get => recentShows;
        private set => SetProperty(ref recentShows, value);
    }

    public void Reload()
    {
        _ = timeZone;
        IsLibraryEmpty = library.ListRoots().Count == 0;
        if (IsLibraryEmpty)
        {
            ContinueWatching = [];
            RecentMovies = [];
            RecentShows = [];
            return;
        }

        ContinueWatching = BuildContinueWatching();
        RecentMovies = library.ListTitles(MediaKind.Movie)
            .OrderByDescending(t => t.AddedUtc)
            .ThenByDescending(t => t.Id)
            .Take(RowLimit)
            .Select(t => PosterWallViewModel.ToCard(t, library, images, statusOf))
            .ToArray();
        RecentShows = library.ListTitles(MediaKind.Tv)
            .OrderByDescending(t => t.AddedUtc)
            .ThenByDescending(t => t.Id)
            .Take(RowLimit)
            .Select(t => PosterWallViewModel.ToCard(t, library, images, statusOf))
            .ToArray();
    }

    private IReadOnlyList<WideCardItem> BuildContinueWatching()
    {
        var list = new List<WideCardItem>();
        foreach (var entry in history.List())
        {
            if (!fileExists(entry.Item.Path))
                continue;

            var fullItem = items.Find(entry.Item.Id) ?? entry.Item;
            var title = fullItem.Binding?.Title ?? fullItem.Identification?.Title ?? fullItem.Title;
            var posText = $"看到 {TimeText.Format(entry.Record.Position)}";
            var detail = fullItem.Identification is { Kind: MediaKind.Tv, Season: { } season, Episode: { } episode }
                ? FormattableString.Invariant($"第 {season} 季 第 {episode} 集 · {posText}")
                : posText;
            var progress = entry.Record.Duration is { Ticks: > 0 } total
                ? Math.Clamp((double)entry.Record.Position.Ticks / total.Ticks, 0, 1)
                : 0;
            var imagePath = images.Frame($"{entry.Item.Id}.jpg");
            var status = TitleStatus.ForFile(statusOf(entry.Item.Id));

            list.Add(new WideCardItem(entry.Item.Id, entry.Item.Path, title, detail, progress, imagePath, status));
            if (list.Count >= RowLimit)
                break;
        }
        return list;
    }
}
