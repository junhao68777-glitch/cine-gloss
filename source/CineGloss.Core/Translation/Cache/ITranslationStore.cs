namespace CineGloss.Core.Translation.Cache;

public enum RevisionState
{
    Building,
    Ready,
    Superseded
}

public sealed record GlossaryLock(string SeriesKey, int Revision);

public sealed record RevisionReference(string Fingerprint, string TrackLabel);

public sealed record TranslationRevision(
    long Id,
    string SourceHash,
    string ProfileFingerprint,
    string CacheKey,
    GlossaryLock? Glossary,
    RevisionState State,
    int CueCount,
    DateTimeOffset CreatedUtc)
{
    public RevisionReference? Reference { get; init; }
}

public interface ITranslationStore
{
    TranslationRevision? Find(string cacheKey, RevisionState state);
    TranslationRevision? LatestReadyForSource(string sourceHash, string excludeCacheKey);
    TranslationRevision CreateBuilding(
        string sourceHash,
        string fingerprint,
        string cacheKey,
        GlossaryLock? glossary,
        int cueCount,
        DateTimeOffset now,
        RevisionReference? reference);
    void SaveResults(long revisionId, IReadOnlyList<CueResult> results);
    IReadOnlyDictionary<int, CueResult> LoadResults(long revisionId);
    int CountResults(long revisionId);
    void Promote(long revisionId);
    void LinkMedia(TrackLink link);
    IReadOnlyList<TrackLink> LinkedTracks(string mediaId);
}
