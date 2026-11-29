namespace CineGloss.Core.Library;

public static class MetadataSecrets
{
    public const string TmdbKey = "CineGloss/tmdb/default";
}

public enum MetadataState { Pending, Matched, Unmatched, Failed }

public enum MetadataErrorKind { Unauthorized, NotFound, RateLimited, Network, Server }

public sealed class MetadataException(MetadataErrorKind kind) : Exception(kind.ToString())
{
    public MetadataErrorKind Kind { get; } = kind;
}

public sealed record MetadataCandidate(
    MediaKind Kind,
    int TmdbId,
    string Title,
    string? OriginalTitle,
    int? Year,
    string? PosterPath);

public sealed record MediaMetadata(
    MediaKind Kind,
    int TmdbId,
    string Title,
    string? OriginalTitle,
    string? Overview,
    double? Rating,
    IReadOnlyList<string> Genres,
    string? ReleaseDate,
    int? RuntimeMinutes,
    int? SeasonCount,
    string? PosterPath,
    string? BackdropPath,
    IReadOnlyList<string> Characters);

public sealed record EpisodeName(int Season, int Episode, string Name);

public sealed record MetadataTarget(long TitleId, MediaKind Kind, string Title, int? Year, IReadOnlyList<int> Seasons);

public interface IMetadataProvider
{
    bool IsConfigured { get; }
    Task<IReadOnlyList<MetadataCandidate>> SearchAsync(MediaKind kind, string query, int? year, CancellationToken ct);
    Task<MediaMetadata> GetAsync(MediaKind kind, int tmdbId, CancellationToken ct);
    Task<IReadOnlyList<EpisodeName>> GetSeasonAsync(int tvId, int season, CancellationToken ct);
    Task DownloadImageAsync(string imagePath, string size, string destinationFile, CancellationToken ct);
    Task TestAsync(CancellationToken ct);
}
