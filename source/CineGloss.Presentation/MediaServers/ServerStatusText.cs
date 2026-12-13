using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Presentation.Text;

namespace CineGloss.Presentation.MediaServers;

public enum StatusTone { Online, Syncing, Offline, Expired }

public static class ServerStatusText
{
    public static (string Text, StatusTone Tone) Format(MediaServerInfo info, ServerSyncState? sync, DateTimeOffset now)
    {
        if (sync is { Phase: SyncPhase.Syncing })
            return ($"正在同步 · 已读取 {sync.ReadItems} 部", StatusTone.Syncing);
        var last = info.LastSyncUtc is { } when ? RelativeTimeText.Format(when, now) : "尚未同步";
        return info.State switch
        {
            ServerState.Expired => ("登录已失效，请重新登录", StatusTone.Expired),
            ServerState.Offline => ($"离线 · {info.ItemCount} 部（显示上次同步的资料）· 上次同步：{last}", StatusTone.Offline),
            _ => ($"在线 · {info.ItemCount} 部 · 上次同步：{last}", StatusTone.Online)
        };
    }
}
