namespace CineGloss.Core.Library;

public sealed record MediaFileInfo(string Path, long Size, DateTimeOffset LastWriteTimeUtc)
{
    public string? DocumentKey { get; init; }
}

public sealed record LibraryRoot(long Id, string Path, int ItemCount, DateTimeOffset? LastScanUtc);

public sealed record ScannedFile(MediaFileInfo File, MediaIdentification? Identification, int IdentifyVersion);

public sealed record IndexedFile(string MediaId, string Path, long Size, DateTimeOffset LastWriteTimeUtc, int? IdentifyVersion, bool IsMissing);

public sealed record ScanChanges(IReadOnlyList<ScannedFile> Changed, IReadOnlyList<string> MissingMediaIds);

public sealed record ScanApplyResult(int Added, int Updated, int Relinked, int Missing);

public sealed record LibraryTitleSummary(long Id, MediaKind Kind, string Title, int? Year, DateTimeOffset AddedUtc,
    int FileCount, IReadOnlyList<int> Seasons)
{
    public string? OriginalTitle { get; init; }
    public string? ReleaseDate { get; init; }
    public double? Rating { get; init; }
    public string? PosterFile { get; init; }
    public string? FrameFile { get; init; }
    public bool IsMatched { get; init; }
    public int? RuntimeMinutes { get; init; }
    public bool IsServerOnly { get; init; }
    public string? ServerName { get; init; }
    /// <summary>TMDB season count; null when not matched (callers fall back to the local seasons).</summary>
    public int? SeasonCount { get; init; }
}

public sealed record LibraryFileEntry(string MediaId, string Path, int? Season, int? Episode, DateTimeOffset AddedUtc)
{
    public long? ServerId { get; init; }
    public bool IsMissing { get; init; }
    public string? ServerAddress { get; init; }
    public string? ServerLibraryName { get; init; }
    public string? FrameFile { get; init; }
    public MediaTechInfo? Tech { get; init; }
    public string? EpisodeName { get; init; }
    public string? EpisodeOverview { get; init; }
    public int? EpisodeRuntimeMinutes { get; init; }
}

public sealed record LibraryTitleDetail(LibraryTitleSummary Summary, IReadOnlyList<LibraryFileEntry> Files)
{
    public string? PreferredSource { get; init; }
    public string? ServerName { get; init; }
    public bool IsServerSource { get; init; }
    public string? Overview { get; init; }
    public IReadOnlyList<string> Genres { get; init; } = [];
    public int? RuntimeMinutes { get; init; }
    public int? SeasonCount { get; init; }
    public string? BackdropFile { get; init; }
    public string? LogoFile { get; init; }
    public int? TmdbId { get; init; }
    public string? Tagline { get; init; }
    public string? TaglineEn { get; init; }
    public string? Certification { get; init; }
    public string? CertificationRegion { get; init; }
    public int? VoteCount { get; init; }
    public IReadOnlyList<string> Countries { get; init; } = [];
    public IReadOnlyList<string> Directors { get; init; } = [];
    public IReadOnlyList<string> Writers { get; init; } = [];
    public IReadOnlyList<string> Composers { get; init; } = [];
    public IReadOnlyList<string> Creators { get; init; } = [];
    public IReadOnlyList<CastMember> Cast { get; init; } = [];
}
