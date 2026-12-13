using System.Globalization;

namespace CineGloss.Core.MediaServers;

public sealed record PlaybackCopy(string MediaId, string Path, long? ServerRowId, bool IsMissing);
public sealed record CopyChoice(PlaybackCopy? Copy, MediaAvailability Reason, bool LocalFellBack);

public static class PlaybackCopyPicker
{
    public static CopyChoice Pick(IReadOnlyList<PlaybackCopy> copies, string? preferredSource,
        Func<string, bool> fileExists, Func<long, ServerStatus?> server)
    {
        var local = copies.FirstOrDefault(copy => copy.ServerRowId is null && !copy.IsMissing && fileExists(copy.Path));
        if (long.TryParse(preferredSource, NumberStyles.None, CultureInfo.InvariantCulture, out var serverId)
            && copies.FirstOrDefault(copy => copy.ServerRowId == serverId && IsServerAvailable(copy, server)) is { } preferred)
            return new(preferred, MediaAvailability.Available, local is null && copies.Any(copy => copy.ServerRowId is null));
        if (local is not null)
            return new(local, MediaAvailability.Available, false);

        var remote = copies
            .Where(copy => IsServerAvailable(copy, server))
            .OrderBy(copy => copy.ServerRowId)
            .FirstOrDefault();
        if (remote is not null)
            return new(remote, MediaAvailability.Available, copies.Any(copy => copy.ServerRowId is null));

        var firstServer = copies.FirstOrDefault(copy => copy.ServerRowId is not null);
        if (firstServer?.ServerRowId is { } unavailableId)
        {
            var state = server(unavailableId);
            var reason = state?.State == ServerState.Expired ? AvailabilityKind.ServerExpired : AvailabilityKind.ServerOffline;
            return new(null, new MediaAvailability(reason, state?.Name), false);
        }
        return new(null, new MediaAvailability(AvailabilityKind.MissingFile), false);
    }

    private static bool IsServerAvailable(PlaybackCopy copy, Func<long, ServerStatus?> server) =>
        !copy.IsMissing && copy.ServerRowId is { } id && server(id)?.State == ServerState.Online;
}
