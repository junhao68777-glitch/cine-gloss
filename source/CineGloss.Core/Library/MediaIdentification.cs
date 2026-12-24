using System.Globalization;
using System.Text.RegularExpressions;

namespace CineGloss.Core.Library;

public enum MediaKind { Movie, Tv }

public sealed record MediaIdentification(MediaKind Kind, string Title, int? Year, int? Season, int? Episode, string SeriesKey);

public static partial class FileNameIdentifier
{
    public const int Version = 3;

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
        if (LocalFilePath.TryParse(path, out _, out var localName))
            path = localName;
        var parts = path.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return null;

        var name = StripBrackets(Path.GetFileNameWithoutExtension(parts[^1]));
        var folderSeason = parts.Length > 1 ? ReadFolderSeason(parts[^2].Trim()) : null;
        var marker = SeasonEpisode().Match(name);
        if (!marker.Success)
            marker = AlternateSeasonEpisode().Match(name);

        if (marker.Success)
            return Tv(name[..marker.Index], parts, folderSeason, Number(marker.Groups[1].Value), Number(marker.Groups[2].Value));

        var episode = ChineseEpisode().Matches(name).FirstOrDefault(IsValidChineseMarker) ?? EpisodeTag().Match(name);
        if (episode.Success)
        {
            var season = ChineseSeason().Matches(name[..episode.Index]).LastOrDefault(IsValidChineseMarker);
            return Tv(name[..(season?.Index ?? episode.Index)], parts, folderSeason,
                season is null ? null : ChineseNumber.Parse(season.Groups[1].Value),
                ChineseNumber.Parse(episode.Groups[1].Value));
        }

        if (EpisodeOnly().Match(name) is { Success: true } episodeOnly &&
            (folderSeason is not null || (parts.Length > 1 && episodeOnly.Index == 0)))
            return Tv(name[..episodeOnly.Index], parts, folderSeason, null, Number(episodeOnly.Groups[1].Value));

        if (ReleaseTag().Match(name) is { Success: true } tag)
            name = name[..tag.Index];
        else
            name = GroupSuffix().Replace(name, "");

        var title = SplitTrailingYear(TrimTitleEnd(CleanTitle(name)), out var year);
        var key = SeriesKeyFor(MediaKind.Movie, title, year);
        return key.Length == 0 ? null : new(MediaKind.Movie, title, year, null, null, key);
    }

    private static MediaIdentification? Tv(string name, string[] parts, int? folderSeason, int? explicitSeason, int? episode)
    {
        if (explicitSeason is not null && folderSeason is not null && explicitSeason != folderSeason)
            return null;

        var title = TrimSeasonSuffix(CleanTitle(name));
        int? year;
        if (title.Length == 0)
            title = FolderTitle(parts, folderSeason is not null, out year);
        else
            year = Number(TrailingYear().Match(title).Groups[1].Value);
        var key = SeriesKeyFor(MediaKind.Tv, title, null);
        return key.Length == 0 ? null : new(MediaKind.Tv, title, year, explicitSeason ?? folderSeason ?? 1, episode, key);
    }

    private static int? ReadFolderSeason(string directory)
    {
        if (SeasonDirectory().Match(directory) is { Success: true } season)
            return Number(season.Groups[1].Value);

        var chinese = ChineseSeason().Match(directory);
        return chinese.Success && chinese.Length == directory.Length
            ? ChineseNumber.Parse(chinese.Groups[1].Value)
            : null;
    }

    private static string FolderTitle(string[] parts, bool parentIsSeason, out int? year)
    {
        var directoryIndex = parts.Length - (parentIsSeason ? 3 : 2);
        if (directoryIndex < 0 || parts[directoryIndex].EndsWith(':'))
        {
            year = null;
            return "";
        }

        var name = StripBrackets(parts[directoryIndex]);
        int cutoff = name.Length;
        Match?[] markers =
        [
            SeasonEpisode().Match(name),
            StandaloneSeason().Match(name),
            ChineseSeason().Matches(name).FirstOrDefault(IsValidChineseMarker),
            ChineseEpisode().Matches(name).FirstOrDefault(IsValidChineseMarker),
            TotalEpisodes().Match(name),
            ReleaseTag().Match(name),
        ];
        foreach (var marker in markers)
        {
            if (marker is { Success: true })
                cutoff = Math.Min(cutoff, marker.Index);
        }
        return SplitTrailingYear(TrimTitleEnd(CleanTitle(name[..cutoff])), out year);
    }

    private static string TrimSeasonSuffix(string title)
    {
        title = TrimTitleEnd(title);
        var chinese = ChineseSeason().Matches(title).LastOrDefault(IsValidChineseMarker);
        if (chinese is not null && chinese.Index + chinese.Length == title.Length)
            title = TrimTitleEnd(title[..chinese.Index]);
        var standalone = StandaloneSeason().Matches(title).LastOrDefault();
        if (standalone is not null && standalone.Index + standalone.Length == title.Length)
            title = TrimTitleEnd(title[..standalone.Index]);
        return title;
    }

    private static string SplitTrailingYear(string title, out int? year)
    {
        year = null;
        if (TrailingMovieYear().Match(title) is not { Success: true, Index: > 0 } match)
            return title;

        year = Number(match.Groups["year"].Value);
        return title[..match.Index].TrimEnd();
    }

    private static bool IsValidChineseMarker(Match marker) => ChineseNumber.Parse(marker.Groups[1].Value) is not null;
    private static string StripBrackets(string text) =>
        BracketSegment().Replace(text, match => BracketYear().IsMatch(match.Value) ? match.Value : " ");
    private static string TrimTitleEnd(string title) => title.TrimEnd(' ', '-', '(', '[');
    private static int? Number(string text) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;
    private static string Normalize(string text) => NonAlphanumeric().Replace(text.ToLowerInvariant(), " ").Trim();
    private static string CleanTitle(string text) => TitleSeparators().Replace(text, " ").Trim();

    [GeneratedRegex(@"(?<![A-Za-z0-9])S([0-9]{1,2})E([0-9]{1,3})(?![A-Za-z0-9])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SeasonEpisode();
    [GeneratedRegex(@"(?<![A-Za-z0-9])([0-9]{1,2})x([0-9]{2,3})(?![A-Za-z0-9])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AlternateSeasonEpisode();
    [GeneratedRegex(@"(?<![A-Za-z0-9])E([0-9]{1,3})(?![A-Za-z0-9])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EpisodeOnly();
    [GeneratedRegex(@"^(?:Season\s*|S)([0-9]{1,2})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SeasonDirectory();
    [GeneratedRegex(@"【[^【】]*】|\[[^\[\]]*\]")]
    private static partial Regex BracketSegment();
    [GeneratedRegex(@"^(?:\[(?:19|20)[0-9]{2}\]|【(?:19|20)[0-9]{2}】)$")]
    private static partial Regex BracketYear();
    [GeneratedRegex(@"第\s*([0-9]{1,3}|[零〇一二两三四五六七八九十]{1,3})\s*[集话話]")]
    private static partial Regex ChineseEpisode();
    [GeneratedRegex(@"第\s*([0-9]{1,2}|[零〇一二两三四五六七八九十]{1,3})\s*季")]
    private static partial Regex ChineseSeason();
    [GeneratedRegex(@"(?<![A-Za-z0-9])EP([0-9]{1,3})(?![A-Za-z0-9])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EpisodeTag();
    [GeneratedRegex(@"(?<![A-Za-z0-9])S([0-9]{1,2})(?![A-Za-z0-9])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex StandaloneSeason();
    [GeneratedRegex(@"全\s*[0-9]+\s*集")]
    private static partial Regex TotalEpisodes();
    [GeneratedRegex(@"(?<![A-Za-z0-9])(?:480p|720p|1080p|2160p|4K|WEB-DL|WEBRip|BluRay|BDRip|HDTV|REMUX|x264|x265|H\.264|H\.265|HEVC|AVC|HDR10|HDR|DV|DDP5\.1|DD5\.1|AAC|Atmos)(?![A-Za-z0-9])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReleaseTag();
    [GeneratedRegex(@"-[A-Za-z0-9]+$")]
    private static partial Regex GroupSuffix();
    [GeneratedRegex(@"(?:^|\s)((?:19|20)[0-9]{2})$")]
    private static partial Regex TrailingYear();
    [GeneratedRegex(@"(?:^|\s)(?:\((?<year>(?:19|20)[0-9]{2})\)|\[(?<year>(?:19|20)[0-9]{2})\]|【(?<year>(?:19|20)[0-9]{2})】|(?<year>(?:19|20)[0-9]{2}))$")]
    private static partial Regex TrailingMovieYear();
    [GeneratedRegex(@"[^\p{L}\p{N}\p{M}]+")]
    private static partial Regex NonAlphanumeric();
    [GeneratedRegex(@"[._\s]+")]
    private static partial Regex TitleSeparators();
}
