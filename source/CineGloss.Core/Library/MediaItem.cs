namespace CineGloss.Core.Library;

public sealed record MediaItem(string Id, string Path, long Size, DateTimeOffset LastWriteTimeUtc, string Title)
{
    public MediaIdentification? Identification { get; init; }
}
