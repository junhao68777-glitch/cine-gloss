using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Translation.Queue;
using System.Globalization;
using CineGloss.Core.Playback;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Library;

public sealed class HomeViewModel(
    ILibraryRepository library,
    IWatchHistoryRepository history,
    IMediaItemRepository items,
    LibraryImages images,
    Func<string, VideoTranslationStatus> statusOf,
    IMediaAvailability availability,
    TimeZoneInfo timeZone,
    IMediaServerRepository? servers = null,
    MediaServerStates? states = null) : ObservableObject
{
    private const int RowLimit = 20;
    /// <summary>The large image rotates through at most this many items (UX-BRW-01).</summary>
    public const int HeroLimit = 5;

    private bool isLibraryEmpty = true;
    private IReadOnlyList<WideCardItem> continueWatching = [];
    private IReadOnlyList<HeroItem> hero = [];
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

    public IReadOnlyList<HeroItem> Hero
    {
        get => hero;
        private set => SetProperty(ref hero, value);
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
        IsLibraryEmpty = library.ListRoots().Count == 0 && (servers?.List().Count ?? 0) == 0;
        if (IsLibraryEmpty)
        {
            ContinueWatching = [];
            Hero = [];
            RecentMovies = [];
            RecentShows = [];
            return;
        }

        var watching = ListWatching();
        ContinueWatching = [.. watching.Take(RowLimit).Select(ToContinueCard)];
        RecentMovies = library.ListTitles(MediaKind.Movie)
            .OrderByDescending(t => t.AddedUtc)
            .ThenByDescending(t => t.Id)
            .Take(RowLimit)
            .Select(t => PosterWallViewModel.ToCard(t, library, images, statusOf, states))
            .ToArray();
        RecentShows = library.ListTitles(MediaKind.Tv)
            .OrderByDescending(t => t.AddedUtc)
            .ThenByDescending(t => t.Id)
            .Take(RowLimit)
            .Select(t => PosterWallViewModel.ToCard(t, library, images, statusOf, states))
            .ToArray();
        Hero = watching.Count > 0
            ? [.. watching.Take(HeroLimit).Select(ToHero)]
            : BuildRecentHero();
    }

    /// <summary>A watched file whose source still exists, with its library title when it belongs to one.</summary>
    private sealed record Watching(MediaItem Item, WatchRecord Record, string Title, int? Season, int? Episode,
        LibraryTitleDetail? Detail, string? ServerName, bool IsOffline, bool FromOtherDevice);

    private List<Watching> ListWatching()
    {
        var list = new List<Watching>();
        foreach (var entry in history.List())
        {
            var available = availability.Check(entry.Item.Path);
            if (available.Kind == AvailabilityKind.MissingFile)
                continue;
            var item = items.Find(entry.Item.Id) ?? entry.Item;
            var title = item.Binding?.Title ?? item.Identification?.Title ?? item.Title;
            var (season, episode) = item.Identification is { Kind: MediaKind.Tv } id ? (id.Season, id.Episode) : (null, null);
            var detail = item.Binding is { } binding ? library.GetTitle(binding.TitleId) : null;
            var serverName = item.ServerId is { } serverId ? states?.Find(serverId)?.Name ?? available.ServerName : null;
            list.Add(new Watching(item, entry.Record, title, season, episode, detail, serverName,
                available.Kind is AvailabilityKind.ServerOffline or AvailabilityKind.ServerExpired, entry.FromOtherDevice));
            if (list.Count >= RowLimit)
                break;
        }
        return list;
    }

    private WideCardItem ToContinueCard(Watching w)
    {
        var episodeText = string.Join(" · ", new[] { w.ServerName, EpisodeText(w.Season, w.Episode) }.OfType<string>());
        return new WideCardItem(w.Item.Id, w.Item.Path, w.Title, episodeText, Progress(w.Record),
            images.Frame(w.Item.FrameFile ?? $"{w.Item.Id}.jpg"), TitleStatus.ForFile(statusOf(w.Item.Id)))
        {
            Footer = WatchFooter(w),
            IsOffline = w.IsOffline
        };
    }

    private HeroItem ToHero(Watching w)
    {
        var meta = new List<string>(4);
        if (EpisodeText(w.Season, w.Episode) is { } episode)
            meta.Add(episode);
        if (w.ServerName is { } serverName)
            meta.Add(serverName);
        AddTitleMeta(meta, w.Detail);
        var (big, local) = Titles(w.Title, w.Detail?.Summary.OriginalTitle);
        return new HeroItem(w.Detail?.Summary.Id, w.Item.Id, w.Item.Path, "继续观看", big, local,
            images.Cached(w.Detail?.LogoFile),
            images.Backdrop(w.Detail?.BackdropFile) ?? images.Frame(w.Item.FrameFile ?? $"{w.Item.Id}.jpg"),
            meta, TitleStatus.ForFile(statusOf(w.Item.Id)), Progress(w.Record), WatchFooter(w));
    }

    private static string? WatchFooter(Watching item)
    {
        if (item.IsOffline)
            return "服务器离线";
        var remaining = RemainingText(item.Record);
        return item.FromOtherDevice
            ? string.Join(" · ", new[] { remaining, "在其他设备上看到这里" }.OfType<string>())
            : remaining;
    }

    /// <summary>No watch history: the most recently added titles, which open their detail page.</summary>
    private IReadOnlyList<HeroItem> BuildRecentHero()
    {
        var recent = library.ListTitles(MediaKind.Movie).Concat(library.ListTitles(MediaKind.Tv))
            .OrderByDescending(t => t.AddedUtc)
            .ThenByDescending(t => t.Id)
            .Take(HeroLimit);
        var list = new List<HeroItem>(HeroLimit);
        foreach (var summary in recent)
        {
            var detail = library.GetTitle(summary.Id);
            var meta = new List<string>(4);
            AddTitleMeta(meta, detail);
            var (big, local) = Titles(summary.Title, summary.OriginalTitle);
            list.Add(new HeroItem(summary.Id, null, null, "最近添加", big, local,
                images.Cached(detail?.LogoFile),
                images.Backdrop(detail?.BackdropFile) ?? images.Poster(summary),
                meta, null, 0, null));
        }
        return list;
    }

    /// <summary>The large title is the original name (as the logo shows it); the Chinese name goes underneath.</summary>
    private static (string Big, string? Local) Titles(string title, string? original) =>
        string.IsNullOrWhiteSpace(original) || string.Equals(original, title, StringComparison.OrdinalIgnoreCase)
            ? (title, null)
            : (original, title);

    /// <summary>Year, genres and rating, joined by dots in the view (UX-BRW-01).</summary>
    private static void AddTitleMeta(List<string> meta, LibraryTitleDetail? detail)
    {
        if (detail is null)
            return;
        if (PosterWallViewModel.EffectiveYear(detail.Summary) is { } year)
            meta.Add(year.ToString(CultureInfo.InvariantCulture));
        if (detail.Genres.Count > 0)
            meta.Add(string.Join(" / ", detail.Genres.Take(2)));
        if (detail.Summary.Rating is { } rating)
            meta.Add("★ " + rating.ToString("0.0", CultureInfo.InvariantCulture));
    }

    private static string? EpisodeText(int? season, int? episode) =>
        season is { } s && episode is { } e ? FormattableString.Invariant($"第 {s} 季 第 {e} 集") : null;

    private static double Progress(WatchRecord record) =>
        record.Duration is { Ticks: > 0 } total
            ? Math.Clamp((double)record.Position.Ticks / total.Ticks, 0, 1)
            : 0;

    /// <summary>"剩 xx 分钟", rounded up; null when the duration is unknown.</summary>
    internal static string? RemainingText(WatchRecord record)
    {
        if (record.Duration is not { Ticks: > 0 } total)
            return null;
        var left = total - record.Position;
        if (left <= TimeSpan.Zero)
            return "已看完";
        return FormattableString.Invariant($"剩 {(int)Math.Ceiling(left.TotalMinutes)} 分钟");
    }
}
