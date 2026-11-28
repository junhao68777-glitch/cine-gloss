namespace CineGloss.Core.Translation.Cache;

public enum DisplaySource
{
    CurrentReady,
    OldConfig,
    Partial,
    None
}

public sealed record TranslationDisplay(
    DisplaySource Source,
    TranslationRevision? Revision,
    IReadOnlyDictionary<int, CueResult> Results)
{
    public static TranslationDisplay Empty { get; } =
        new(DisplaySource.None, null, new Dictionary<int, CueResult>());
}

public enum VideoTranslationState
{
    NotTranslated,
    Partial,
    Translated
}

public sealed class TranslationCache(ITranslationStore store)
{
    public TranslationDisplay Resolve(string sourceHash, string cacheKey)
    {
        var currentReady = store.Find(cacheKey, RevisionState.Ready);
        if (currentReady is not null)
            return new TranslationDisplay(DisplaySource.CurrentReady, currentReady, store.LoadResults(currentReady.Id));

        var oldReady = store.LatestReadyForSource(sourceHash, cacheKey);
        if (oldReady is not null)
            return new TranslationDisplay(DisplaySource.OldConfig, oldReady, store.LoadResults(oldReady.Id));

        var building = store.Find(cacheKey, RevisionState.Building);
        if (building is not null)
        {
            var results = store.LoadResults(building.Id);
            if (results.Count > 0)
                return new TranslationDisplay(DisplaySource.Partial, building, results);
        }

        return TranslationDisplay.Empty;
    }

    public (VideoTranslationState State, int Done, int Total) StatusOf(string sourceHash, string cacheKey, int cueCount)
    {
        var currentReady = store.Find(cacheKey, RevisionState.Ready);
        if (currentReady is not null)
        {
            var total = cueCount > 0 ? cueCount : currentReady.CueCount;
            return (VideoTranslationState.Translated, total, total);
        }

        var oldReady = store.LatestReadyForSource(sourceHash, cacheKey);
        if (oldReady is not null)
        {
            var total = cueCount > 0 ? cueCount : oldReady.CueCount;
            return (VideoTranslationState.Translated, total, total);
        }

        var building = store.Find(cacheKey, RevisionState.Building);
        if (building is not null)
        {
            var total = cueCount > 0 ? cueCount : building.CueCount;
            var done = store.CountResults(building.Id);
            if (done <= 0)
                return (VideoTranslationState.NotTranslated, 0, total);
            if (total > 0 && done >= total)
                return (VideoTranslationState.Translated, total, total);
            return (VideoTranslationState.Partial, done, total);
        }

        return (VideoTranslationState.NotTranslated, 0, cueCount);
    }
}
