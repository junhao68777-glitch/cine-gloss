namespace CineGloss.Core.Library;

public static class MetadataSecrets
{
    public const string TmdbKey = "CineGloss/tmdb/default";
}

public enum MetadataState { Pending, Matched, Unmatched, Failed }

/// <summary>Bumped when the fields fetched from TMDB change; matched titles saved with an older version are fetched again by their TMDB ID.</summary>
public static class MetadataVersion
{
    public const int Current = 2;
}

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
    IReadOnlyList<string> Characters)
{
    /// <summary>Tagline in the request language (zh-CN); null when TMDB has none.</summary>
    public string? Tagline { get; init; }
    /// <summary>English tagline from the translations list.</summary>
    public string? TaglineEn { get; init; }
    /// <summary>Title logo image path (PNG only), English first.</summary>
    public string? LogoPath { get; init; }
    public string? Certification { get; init; }
    /// <summary>ISO 3166-1 code of the country the certification belongs to.</summary>
    public string? CertificationRegion { get; init; }
    public int? VoteCount { get; init; }
    /// <summary>ISO 3166-1 codes of the production countries.</summary>
    public IReadOnlyList<string> Countries { get; init; } = [];
    public IReadOnlyList<string> Directors { get; init; } = [];
    public IReadOnlyList<string> Writers { get; init; } = [];
    public IReadOnlyList<string> Composers { get; init; } = [];
    /// <summary>TV only: the "created by" names.</summary>
    public IReadOnlyList<string> Creators { get; init; } = [];
    public IReadOnlyList<CastMember> Cast { get; init; } = [];
}

/// <summary>One billed cast member. ProfileFile is the cached image name once downloaded.</summary>
public sealed record CastMember(int PersonId, string Name, string? Character, string? ProfilePath)
{
    public string? ProfileFile { get; init; }
}

public sealed record EpisodeName(int Season, int Episode, string Name)
{
    public string? Overview { get; init; }
    public int? RuntimeMinutes { get; init; }
}

/// <summary>Cached image file names (under the posters folder) saved with a title's metadata.</summary>
public sealed record MetadataImages(string? Poster, string? Backdrop, string? Logo);

public sealed record MetadataTarget(long TitleId, MediaKind Kind, string Title, int? Year, IReadOnlyList<int> Seasons)
{
    /// <summary>Set for a matched title whose saved metadata is older than <see cref="MetadataVersion.Current"/>.</summary>
    public int? TmdbId { get; init; }
    public bool IsManual { get; init; }
}

public interface IMetadataProvider
{
    bool IsConfigured { get; }
    Task<IReadOnlyList<MetadataCandidate>> SearchAsync(MediaKind kind, string query, int? year, CancellationToken ct);
    Task<MediaMetadata> GetAsync(MediaKind kind, int tmdbId, CancellationToken ct);
    Task<IReadOnlyList<EpisodeName>> GetSeasonAsync(int tvId, int season, CancellationToken ct);
    Task DownloadImageAsync(string imagePath, string size, string destinationFile, CancellationToken ct);
    Task TestAsync(CancellationToken ct);
}
