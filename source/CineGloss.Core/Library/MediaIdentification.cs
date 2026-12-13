using System.Globalization;
using System.Text.RegularExpressions;

namespace CineGloss.Core.Library;

public enum MediaKind { Movie, Tv }

public sealed record MediaIdentification(MediaKind Kind, string Title, int? Year, int? Season, int? Episode, string SeriesKey);

public static partial class FileNameIdentifier
{
    public const int Version = 2;

    public static string SeriesKeyFor(MediaKind kind, string title, int? year)
    {
        var key = Normalize(title);
        if (key.Length == 0)
            return string.Empty;

        return kind == MediaKind.Tv
            ? $"tv:{key}"
            : year is null
                ? $"movie:{key}"
                : FormattableString.Invariant($"movie:{key} {year}");
    }

    public static MediaIdentification? Identify(string path)
    {
        var parts = path.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return null;

        var name = Path.GetFileNameWithoutExtension(parts[^1]);
        var directory = parts.Length > 1 ? SeasonDirectory().Match(parts[^2]) : Match.Empty;
        var folderSeason = Number(directory.Groups[1].Value);
        var marker = SeasonEpisode().Match(name);
        if (!marker.Success)
            marker = AlternateSeasonEpisode().Match(name);

        if (marker.Success)
        {
            var season = Number(marker.Groups[1].Value);
            if (folderSeason is not null && folderSeason != season)
                return null;
            return Tv(name[..marker.Index], season, Number(marker.Groups[2].Value));
        }

        if (folderSeason is not null && EpisodeOnly().Match(name) is { Success: true } episode)
            return Tv(name[..episode.Index], folderSeason, Number(episode.Groups[1].Value));

        if (ReleaseTag().Match(name) is { Success: true } tag)
            name = name[..tag.Index];
        else
            name = GroupSuffix().Replace(name, "");

        var title = CleanTitle(name).TrimEnd(' ', '-', '(', '[');
        int? year = null;
        if (TrailingMovieYear().Match(title) is { Success: true, Index: > 0 } yearMatch)
        {
            year = Number(yearMatch.Groups["year"].Value);
            title = title[..yearMatch.Index].TrimEnd();
        }
        var key = SeriesKeyFor(MediaKind.Movie, title, year);
        return key.Length == 0 ? null : new(MediaKind.Movie, title, year, null, null, key);
    }

    private static MediaIdentification? Tv(string name, int? season, int? episode)
    {
        var title = CleanTitle(name);
        var key = SeriesKeyFor(MediaKind.Tv, title, null);
        return key.Length == 0 ? null : new(MediaKind.Tv, title, Number(TrailingYear().Match(title).Groups[1].Value),
            season, episode, key);
    }

    private static int? Number(string text) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;
    private static string Normalize(string text) => NonAlphanumeric().Replace(text.ToLowerInvariant(), " ").Trim();
    private static string CleanTitle(string text) => TitleSeparators().Replace(text, " ").Trim();

    [GeneratedRegex(@"(?<![\p{L}\p{N}])S([0-9]{1,2})E([0-9]{1,3})(?![\p{L}\p{N}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SeasonEpisode();
    [GeneratedRegex(@"(?<![\p{L}\p{N}])([0-9]{1,2})x([0-9]{2,3})(?![\p{L}\p{N}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AlternateSeasonEpisode();
    [GeneratedRegex(@"(?<![\p{L}\p{N}])E([0-9]{1,3})(?![\p{L}\p{N}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EpisodeOnly();
    [GeneratedRegex(@"^Season\s*([0-9]{1,2})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SeasonDirectory();
    [GeneratedRegex(@"(?<![\p{L}\p{N}])(?:480p|720p|1080p|2160p|4K|WEB-DL|WEBRip|BluRay|BDRip|HDTV|REMUX|x264|x265|H\.264|H\.265|HEVC|AVC|HDR10|HDR|DV|DDP5\.1|DD5\.1|AAC|Atmos)(?![\p{L}\p{N}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReleaseTag();
    [GeneratedRegex(@"-[A-Za-z0-9]+$")]
    private static partial Regex GroupSuffix();
    [GeneratedRegex(@"(?:^|\s)((?:19|20)[0-9]{2})$")]
    private static partial Regex TrailingYear();
    [GeneratedRegex(@"(?:^|\s)(?:\((?<year>(?:19|20)[0-9]{2})\)|\[(?<year>(?:19|20)[0-9]{2})\]|(?<year>(?:19|20)[0-9]{2}))$")]
    private static partial Regex TrailingMovieYear();
    [GeneratedRegex(@"[^\p{L}\p{N}\p{M}]+")]
    private static partial Regex NonAlphanumeric();
    [GeneratedRegex(@"[._\s]+")]
    private static partial Regex TitleSeparators();
}
