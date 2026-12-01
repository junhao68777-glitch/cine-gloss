using System.Globalization;
using System.Text.Json;
using CineGloss.Core.Library;

namespace CineGloss.Infrastructure.Metadata;

internal static class TmdbJson
{
    public static IReadOnlyList<MetadataCandidate> ParseSearch(MediaKind kind, string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
            return [];

        var list = new List<MetadataCandidate>();
        foreach (var item in results.EnumerateArray())
        {
            if (!TryReadInt(item, "id", out var id))
                continue;

            var title = ReadString(item, kind == MediaKind.Tv ? "name" : "title");
            if (string.IsNullOrWhiteSpace(title))
                continue;

            var original = ReadString(item, kind == MediaKind.Tv ? "original_name" : "original_title");
            var date = ReadString(item, kind == MediaKind.Tv ? "first_air_date" : "release_date");
            var poster = ReadString(item, "poster_path");
            list.Add(new MetadataCandidate(kind, id, title, original, ParseYear(date), poster));
        }
        return list;
    }

    public static MediaMetadata ParseDetail(MediaKind kind, string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var id = TryReadInt(root, "id", out var tmdbId) ? tmdbId : 0;
        var title = ReadString(root, kind == MediaKind.Tv ? "name" : "title") ?? string.Empty;
        var original = ReadString(root, kind == MediaKind.Tv ? "original_name" : "original_title");
        var overview = ReadString(root, "overview");
        if (string.IsNullOrWhiteSpace(overview))
            overview = null;

        double? rating = null;
        if (root.TryGetProperty("vote_average", out var vote) && vote.ValueKind == JsonValueKind.Number && vote.TryGetDouble(out var val) && val > 0)
            rating = val;

        var genres = new List<string>();
        if (root.TryGetProperty("genres", out var genresEl) && genresEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var g in genresEl.EnumerateArray())
            {
                if (ReadString(g, "name") is { Length: > 0 } name)
                    genres.Add(name);
            }
        }

        var releaseDate = ReadString(root, kind == MediaKind.Tv ? "first_air_date" : "release_date");
        if (string.IsNullOrWhiteSpace(releaseDate))
            releaseDate = null;

        int? runtime = kind == MediaKind.Movie && TryReadInt(root, "runtime", out var rt) && rt > 0 ? rt : null;
        int? seasonCount = kind == MediaKind.Tv && TryReadInt(root, "number_of_seasons", out var sc) && sc > 0 ? sc : null;
        var poster = ReadString(root, "poster_path");
        var backdrop = ReadString(root, "backdrop_path");
        var characters = ParseCharacters(kind, root);

        var (certification, certificationRegion) = ParseCertification(kind, root);
        var tagline = Blank(ReadString(root, "tagline"));
        var taglineEn = Blank(ParseEnglishTagline(root));
        if (taglineEn is not null && string.Equals(taglineEn, tagline, StringComparison.Ordinal))
            tagline = null;

        return new MediaMetadata(kind, id, title, original, overview, rating, genres, releaseDate,
            runtime, seasonCount, poster, backdrop, characters)
        {
            Tagline = tagline,
            TaglineEn = taglineEn,
            LogoPath = ParseLogo(root),
            Certification = certification,
            CertificationRegion = certificationRegion,
            VoteCount = TryReadInt(root, "vote_count", out var votes) && votes > 0 ? votes : null,
            Countries = ParseCountries(root),
            Directors = ParseCrew(kind, root, ["Director"], 3),
            Writers = ParseWriters(kind, root),
            Composers = ParseCrew(kind, root, ["Original Music Composer", "Music"], 3),
            Creators = kind == MediaKind.Tv ? ParseNames(root, "created_by", 3) : [],
            Cast = ParseCast(kind, root)
        };
    }

    /// <summary>Most cast members shown on the detail page (UX-BRW-12).</summary>
    public const int MaxCast = 10;

    private static readonly string[] CertificationRegions = ["US", "CN", "GB"];
    private static readonly string[] LogoLanguages = ["en", "zh", ""];

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>English tagline from append_to_response=translations; US first, then any English entry.</summary>
    private static string? ParseEnglishTagline(JsonElement root)
    {
        if (!root.TryGetProperty("translations", out var outer) ||
            !outer.TryGetProperty("translations", out var list) || list.ValueKind != JsonValueKind.Array)
            return null;

        string? any = null;
        foreach (var item in list.EnumerateArray())
        {
            if (ReadString(item, "iso_639_1") != "en" || !item.TryGetProperty("data", out var data))
                continue;
            var text = Blank(ReadString(data, "tagline"));
            if (text is null)
                continue;
            if (ReadString(item, "iso_3166_1") == "US")
                return text;
            any ??= text;
        }
        return any;
    }

    /// <summary>The title logo (PNG only; SVG cannot be shown as a bitmap): English first, then Chinese, then no-language, best voted.</summary>
    private static string? ParseLogo(JsonElement root)
    {
        if (!root.TryGetProperty("images", out var images) ||
            !images.TryGetProperty("logos", out var logos) || logos.ValueKind != JsonValueKind.Array)
            return null;

        foreach (var language in LogoLanguages)
        {
            string? best = null;
            var bestVote = double.MinValue;
            foreach (var logo in logos.EnumerateArray())
            {
                var path = ReadString(logo, "file_path");
                if (path is null || !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    continue;
                if ((ReadString(logo, "iso_639_1") ?? "") != language)
                    continue;
                var vote = logo.TryGetProperty("vote_average", out var v) && v.TryGetDouble(out var d) ? d : 0;
                if (vote > bestVote)
                {
                    best = path;
                    bestVote = vote;
                }
            }
            if (best is not null)
                return best;
        }
        return null;
    }

    /// <summary>Movie: release_dates (theatrical first); TV: content_ratings. US, then CN, then GB, then the first region with one.</summary>
    private static (string? Rating, string? Region) ParseCertification(MediaKind kind, JsonElement root)
    {
        var byRegion = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (kind == MediaKind.Movie)
        {
            if (root.TryGetProperty("release_dates", out var outer) &&
                outer.TryGetProperty("results", out var results) && results.ValueKind == JsonValueKind.Array)
            {
                foreach (var region in results.EnumerateArray())
                {
                    var code = ReadString(region, "iso_3166_1");
                    if (code is null || !region.TryGetProperty("release_dates", out var dates) || dates.ValueKind != JsonValueKind.Array)
                        continue;
                    string? chosen = null;
                    foreach (var date in dates.EnumerateArray())
                    {
                        var cert = Blank(ReadString(date, "certification"));
                        if (cert is null)
                            continue;
                        if (TryReadInt(date, "type", out var type) && type == 3)
                        {
                            chosen = cert;
                            break;
                        }
                        chosen ??= cert;
                    }
                    if (chosen is not null)
                        byRegion.TryAdd(code, chosen);
                }
            }
        }
        else if (root.TryGetProperty("content_ratings", out var outer) &&
                 outer.TryGetProperty("results", out var results) && results.ValueKind == JsonValueKind.Array)
        {
            foreach (var region in results.EnumerateArray())
            {
                if (ReadString(region, "iso_3166_1") is { } code && Blank(ReadString(region, "rating")) is { } rating)
                    byRegion.TryAdd(code, rating);
            }
        }

        foreach (var code in CertificationRegions)
        {
            if (byRegion.TryGetValue(code, out var rating))
                return (rating, code);
        }
        var first = byRegion.FirstOrDefault();
        return first.Key is null ? (null, null) : (first.Value, first.Key);
    }

    private static IReadOnlyList<string> ParseCountries(JsonElement root)
    {
        var list = new List<string>();
        if (root.TryGetProperty("production_countries", out var countries) && countries.ValueKind == JsonValueKind.Array)
        {
            foreach (var c in countries.EnumerateArray())
            {
                if (ReadString(c, "iso_3166_1") is { Length: 2 } code && !list.Contains(code))
                    list.Add(code);
            }
        }
        if (list.Count == 0 && root.TryGetProperty("origin_country", out var origin) && origin.ValueKind == JsonValueKind.Array)
        {
            foreach (var c in origin.EnumerateArray())
            {
                if (c.ValueKind == JsonValueKind.String && c.GetString() is { Length: 2 } code && !list.Contains(code))
                    list.Add(code);
            }
        }
        return list;
    }

    /// <summary>Screenplay and writer credits; story credits only when neither exists.</summary>
    private static IReadOnlyList<string> ParseWriters(MediaKind kind, JsonElement root)
    {
        var writers = ParseCrew(kind, root, ["Screenplay", "Writer"], 3);
        return writers.Count > 0 ? writers : ParseCrew(kind, root, ["Story", "Novel"], 3);
    }

    /// <summary>Distinct names whose job is one of <paramref name="jobs"/>, in credit order. TV reads aggregate_credits, where jobs are a list.</summary>
    private static IReadOnlyList<string> ParseCrew(MediaKind kind, JsonElement root, string[] jobs, int max)
    {
        var list = new List<string>();
        var source = kind == MediaKind.Tv ? "aggregate_credits" : "credits";
        if (!root.TryGetProperty(source, out var credits) ||
            !credits.TryGetProperty("crew", out var crew) || crew.ValueKind != JsonValueKind.Array)
            return list;

        foreach (var member in crew.EnumerateArray())
        {
            var name = Blank(ReadString(member, "name"));
            if (name is null || list.Contains(name, StringComparer.OrdinalIgnoreCase) || !HasJob(member, jobs))
                continue;
            list.Add(name);
            if (list.Count >= max)
                break;
        }
        return list;
    }

    private static bool HasJob(JsonElement member, string[] jobs)
    {
        if (ReadString(member, "job") is { } job)
            return jobs.Contains(job, StringComparer.Ordinal);
        if (member.TryGetProperty("jobs", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in list.EnumerateArray())
            {
                if (ReadString(item, "job") is { } j && jobs.Contains(j, StringComparer.Ordinal))
                    return true;
            }
        }
        return false;
    }

    private static IReadOnlyList<string> ParseNames(JsonElement root, string property, int max)
    {
        var list = new List<string>();
        if (root.TryGetProperty(property, out var items) && items.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in items.EnumerateArray())
            {
                if (Blank(ReadString(item, "name")) is { } name && !list.Contains(name, StringComparer.OrdinalIgnoreCase))
                    list.Add(name);
                if (list.Count >= max)
                    break;
            }
        }
        return list;
    }

    /// <summary>First <see cref="MaxCast"/> billed people; a TV actor's character is their first listed role.</summary>
    private static IReadOnlyList<CastMember> ParseCast(MediaKind kind, JsonElement root)
    {
        var list = new List<CastMember>();
        var source = kind == MediaKind.Tv ? "aggregate_credits" : "credits";
        if (!root.TryGetProperty(source, out var credits) ||
            !credits.TryGetProperty("cast", out var cast) || cast.ValueKind != JsonValueKind.Array)
            return list;

        var seen = new HashSet<int>();
        foreach (var member in cast.EnumerateArray())
        {
            if (!TryReadInt(member, "id", out var personId) || !seen.Add(personId))
                continue;
            var name = Blank(ReadString(member, "name"));
            if (name is null)
                continue;
            var character = Blank(ReadString(member, "character"));
            if (character is null && member.TryGetProperty("roles", out var roles) && roles.ValueKind == JsonValueKind.Array)
            {
                foreach (var role in roles.EnumerateArray())
                {
                    character = Blank(ReadString(role, "character"));
                    if (character is not null)
                        break;
                }
            }
            list.Add(new CastMember(personId, name, character, ReadString(member, "profile_path")));
            if (list.Count >= MaxCast)
                break;
        }
        return list;
    }

    public static IReadOnlyList<EpisodeName> ParseSeason(int season, string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("episodes", out var episodes) || episodes.ValueKind != JsonValueKind.Array)
            return [];

        var list = new List<EpisodeName>();
        foreach (var ep in episodes.EnumerateArray())
        {
            if (!TryReadInt(ep, "episode_number", out var number))
                continue;
            var name = ReadString(ep, "name");
            if (string.IsNullOrWhiteSpace(name))
                continue;
            list.Add(new EpisodeName(season, number, name)
            {
                Overview = Blank(ReadString(ep, "overview")),
                RuntimeMinutes = TryReadInt(ep, "runtime", out var minutes) && minutes > 0 ? minutes : null
            });
        }
        return list;
    }

    private static IReadOnlyList<string> ParseCharacters(MediaKind kind, JsonElement root)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list = new List<string>();

        void Add(string? raw)
        {
            if (list.Count >= 20 || string.IsNullOrWhiteSpace(raw))
                return;
            var trimmed = raw.Trim();
            if (trimmed.Length > 0 && seen.Add(trimmed))
                list.Add(trimmed);
        }

        if (kind == MediaKind.Movie)
        {
            if (root.TryGetProperty("credits", out var credits) &&
                credits.TryGetProperty("cast", out var cast) &&
                cast.ValueKind == JsonValueKind.Array)
            {
                foreach (var member in cast.EnumerateArray())
                {
                    Add(ReadString(member, "character"));
                    if (list.Count >= 20)
                        break;
                }
            }
        }
        else
        {
            if (root.TryGetProperty("aggregate_credits", out var credits) &&
                credits.TryGetProperty("cast", out var cast) &&
                cast.ValueKind == JsonValueKind.Array)
            {
                foreach (var member in cast.EnumerateArray())
                {
                    if (member.TryGetProperty("roles", out var roles) && roles.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var role in roles.EnumerateArray())
                        {
                            Add(ReadString(role, "character"));
                            if (list.Count >= 20)
                                break;
                        }
                    }
                    else
                    {
                        Add(ReadString(member, "character"));
                    }
                    if (list.Count >= 20)
                        break;
                }
            }
        }

        return list;
    }

    private static int? ParseYear(string? date) =>
        date is { Length: >= 4 } && int.TryParse(date.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            ? year
            : null;

    private static string? ReadString(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static bool TryReadInt(JsonElement element, string name, out int number)
    {
        if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) &&
            value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out number))
            return true;
        number = 0;
        return false;
    }
}
