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

        return new MediaMetadata(kind, id, title, original, overview, rating, genres, releaseDate,
            runtime, seasonCount, poster, backdrop, characters);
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
            list.Add(new EpisodeName(season, number, name));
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
