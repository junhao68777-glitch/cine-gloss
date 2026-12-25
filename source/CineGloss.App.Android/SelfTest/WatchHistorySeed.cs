using System.Text.Json;
using Android.Util;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Storage;

namespace CineGloss.App.Android.SelfTest;

internal static class WatchHistorySeed
{
    private const string Tag = "CGSELFTEST";

    public static LibraryTitleSummary? Show(ILibraryRepository library)
    {
        var shows = library.ListTitles(MediaKind.Tv);
        return shows.FirstOrDefault(title => title.Title is "权力的游戏" or "Game of Thrones" ||
            title.OriginalTitle == "Game of Thrones") ?? shows.FirstOrDefault();
    }

    public static void Apply(AppServices services, bool clear)
    {
        var history = services.Get<IWatchHistoryRepository>();
        var marker = Path.Combine(services.Get<AppDataPaths>().Root, "self-test-watch.json");
        var previous = File.Exists(marker) ? JsonSerializer.Deserialize<WatchRecord[]>(File.ReadAllText(marker)) ?? [] : [];
        foreach (var record in previous)
            if (history.Find(record.MediaId) == record)
                history.Delete(record.MediaId, DateTimeOffset.UnixEpoch);
        if (File.Exists(marker))
            File.Delete(marker);
        if (clear)
        {
            Log.Info(Tag, "seed cleared");
            return;
        }

        var library = services.Get<ILibraryRepository>();
        var show = Show(library);
        var movie = library.ListTitles(MediaKind.Movie).FirstOrDefault();
        var episodes = show is null ? [] : library.GetTitle(show.Id)?.Files.Where(file => !file.IsMissing)
            .OrderBy(file => file.Season).ThenBy(file => file.Episode).DistinctBy(file => (file.Season, file.Episode))
            .Take(2).ToArray() ?? [];
        var film = movie is null ? null : library.GetTitle(movie.Id)?.Files.FirstOrDefault(file => !file.IsMissing);
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var records = new List<WatchRecord>();
        if (episodes.Length >= 1)
            Add(episodes[0], 0.25, 1, episodes[0].EpisodeRuntimeMinutes);
        if (episodes.Length >= 2)
            Add(episodes[1], 0.62, 0, episodes[1].EpisodeRuntimeMinutes);
        if (film is not null)
            Add(film, 0.30, 2, movie?.RuntimeMinutes);

        // Write the cleanup record before the database rows so an interrupted run is recoverable.
        File.WriteAllText(marker + ".tmp", JsonSerializer.Serialize(records.ToArray()));
        File.Move(marker + ".tmp", marker, overwrite: true);
        foreach (var record in records)
            history.Save(record);
        Log.Info(Tag, $"seed added={records.Count}");

        void Add(LibraryFileEntry file, double progress, int secondsAgo, int? durationMinutes)
        {
            if (history.Find(file.MediaId) is not null)
                return;
            var duration = file.Tech?.Duration ?? TimeSpan.FromMinutes(durationMinutes ?? 50);
            var durationMs = (long)duration.TotalMilliseconds;
            if (durationMs <= 0)
                durationMs = (long)TimeSpan.FromMinutes(durationMinutes is > 0 ? durationMinutes.Value : 50).TotalMilliseconds;
            records.Add(new WatchRecord(file.MediaId, DateTimeOffset.FromUnixTimeMilliseconds(now - secondsAgo * 1000),
                TimeSpan.FromMilliseconds((long)Math.Round(durationMs * progress)),
                TimeSpan.FromMilliseconds(durationMs), false));
        }
    }
}
