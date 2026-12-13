using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Presentation.MediaServers;
using Xunit;

namespace CineGloss.Presentation.Tests.MediaServers;

public sealed class ServerStatusTextTests
{
    [Theory]
    [InlineData(ServerState.Online, false, StatusTone.Online, "在线 · 8 部 · 上次同步：5 分钟前")]
    [InlineData(ServerState.Online, true, StatusTone.Syncing, "正在同步 · 已读取 6 部")]
    [InlineData(ServerState.Offline, false, StatusTone.Offline, "离线 · 8 部（显示上次同步的资料）· 上次同步：5 分钟前")]
    [InlineData(ServerState.Expired, false, StatusTone.Expired, "登录已失效，请重新登录")]
    public void Formats_status(ServerState state, bool syncing, StatusTone tone, string text)
    {
        var now = DateTimeOffset.UnixEpoch.AddDays(1);
        MediaServerInfo info = new(1, ServerKind.Emby, "id", "Test", "http://localhost", "u", "user", now)
        {
            State = state, ItemCount = 8, LastSyncUtc = now.AddMinutes(-5)
        };
        ServerSyncState? sync = syncing ? new(1, info.Name, info.Kind, SyncPhase.Syncing, 6) : null;
        Assert.Equal((text, tone), ServerStatusText.Format(info, sync, now));
    }
}
