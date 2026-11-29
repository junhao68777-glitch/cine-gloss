using System.Globalization;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.Translation.Queue;

namespace CineGloss.Core.SeriesContext;

public static class SeriesRequests
{
    public static SeriesRequest? From(MediaItem? item)
    {
        if (item?.Identification is not { } identity)
            return null;

        if (item.Binding is { TmdbId: { } tmdbId } binding)
        {
            var kind = binding.Kind == MediaKind.Tv ? "tv" : "movie";
            var primaryKey = string.Create(CultureInfo.InvariantCulture, $"tmdb:{kind}:{tmdbId}");
            var facts = new SeriesFacts(binding.Title, binding.OriginalTitle, binding.Overview, binding.Characters);
            return new SeriesRequest(primaryKey, identity.Title, identity.Year, identity.Season)
            {
                FallbackSeriesKey = identity.SeriesKey,
                Facts = facts
            };
        }

        return new SeriesRequest(identity.SeriesKey, identity.Title, identity.Year, identity.Season);
    }

    public static SeriesContextRecord? LatestReady(ISeriesContextStore store, SeriesRequest request)
    {
        if (store.LatestReady(request.SeriesKey) is { } primary)
            return primary;
        if (!string.IsNullOrEmpty(request.FallbackSeriesKey) &&
            !string.Equals(request.FallbackSeriesKey, request.SeriesKey, StringComparison.Ordinal))
            return store.LatestReady(request.FallbackSeriesKey);
        return null;
    }
}
