using CineGloss.Core.Library;

namespace CineGloss.Core.MediaServers;

public sealed record TitleCandidate(long TitleId, bool IsServerSource);

public static class TitleMergePlanner
{
    public static string ServerGroupKey(MediaKind kind, int? tmdbId, string serverId, string itemId)
    {
        if (tmdbId is { } id)
            return FormattableString.Invariant($"tmdb:{(kind == MediaKind.Movie ? "movie" : "tv")}:{id}");
        return $"srv:{serverId}:{itemId}";
    }

    public static long? ChooseExisting(IReadOnlyList<TitleCandidate> candidates) =>
        candidates.OrderBy(candidate => candidate.IsServerSource).ThenBy(candidate => candidate.TitleId)
            .FirstOrDefault()?.TitleId;

    public static IReadOnlyList<long> TitlesToAbsorb(long localTitleId, IReadOnlyList<TitleCandidate> candidates) =>
        candidates.Where(candidate => candidate.IsServerSource && candidate.TitleId != localTitleId)
            .Select(candidate => candidate.TitleId).OrderBy(id => id).ToArray();
}
