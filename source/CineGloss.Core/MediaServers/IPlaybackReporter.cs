namespace CineGloss.Core.MediaServers;

public interface IPlaybackReporter
{
    event EventHandler<ServerNotice>? Notice;
    void Started(string mediaId, TimeSpan position);
    void Progress(string mediaId, TimeSpan position, bool paused);
    void Stopped(string mediaId, TimeSpan position, bool completed);
}

public enum ServerNoticeKind { ProgressDeferred, LoginExpired }
public sealed record ServerNotice(long ServerRowId, string ServerName, ServerNoticeKind Kind);
