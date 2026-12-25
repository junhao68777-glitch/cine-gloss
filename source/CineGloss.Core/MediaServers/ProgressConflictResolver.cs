using CineGloss.Core.Playback;

namespace CineGloss.Core.MediaServers;

public enum RemoteDecision { KeepLocal, TakeRemote }
public enum PendingDecision { Replay, Discard }

public static class ProgressConflictResolver
{
    public static readonly TimeSpan OwnPushWindow = TimeSpan.FromMinutes(1);

    public static RemoteDecision Resolve(WatchRecord? local, DateTimeOffset? pushedUtc, DateTimeOffset? deletedUtc,
        ServerUserData remote)
    {
        if (remote.LastPlayedDate is not { } remoteUtc)
            return RemoteDecision.KeepLocal;
        if (deletedUtc is { } deleted && remoteUtc - deleted <= OwnPushWindow)
            return RemoteDecision.KeepLocal;
        if (local is not null && remoteUtc <= local.LastWatchedUtc)
            return RemoteDecision.KeepLocal;
        if (pushedUtc is { } pushed && remoteUtc - pushed <= OwnPushWindow)
            return RemoteDecision.KeepLocal;
        return RemoteDecision.TakeRemote;
    }

    public static WatchRecord ToRecord(string mediaId, ServerUserData remote, TimeSpan? duration) =>
        new(mediaId, remote.LastPlayedDate ?? throw new ArgumentException("Remote progress requires a timestamp.", nameof(remote)),
            TimeSpan.FromTicks(remote.PlaybackPositionTicks), duration, remote.Played);

    public static PendingDecision ResolvePending(PendingProgress pending, ServerUserData? remote) =>
        remote?.LastPlayedDate is { } remoteUtc && remoteUtc > pending.RecordedUtc
            ? PendingDecision.Discard
            : PendingDecision.Replay;
}
