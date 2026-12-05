namespace CineGloss.Core.Translation.Cache;

public sealed record TrackLink(string MediaId, string TrackId, string TrackLabel, string SourceHash, DateTimeOffset LinkedUtc)
{
    public string ReferenceFingerprint { get; init; } = "";
}
