namespace CineGloss.Core.Library;

public sealed record TitleBinding(
    long TitleId,
    MediaKind Kind,
    int? TmdbId,
    string? Title,
    string? OriginalTitle,
    string? Overview,
    IReadOnlyList<string> Characters);

public sealed record MediaItem(string Id, string Path, long Size, DateTimeOffset LastWriteTimeUtc, string Title)
{
    public long? ServerId { get; init; }
    public string? FrameFile { get; init; }
    public MediaIdentification? Identification { get; init; }
    public TitleBinding? Binding { get; init; }
}
