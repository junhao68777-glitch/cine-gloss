using CineGloss.Core.Playback;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Presentation.Recent;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Recent;

public sealed class RecentViewModelTests
{
    [Fact]
    public void Formats_progress_and_marks_missing_files()
    {
        var store = new MemoryHistory();
        var id = Add(store, "sample.mkv");
        var zone = TimeZoneInfo.CreateCustomTimeZone("utc8", TimeSpan.FromHours(8), "utc8", "utc8");
        var vm = new RecentViewModel(store, new TestMediaAvailability(_ => false), zone);
        vm.Reload();
        var row = Assert.Single(vm.Items);
        Assert.Equal(id, row.MediaId);
        Assert.Equal("看到 30:00 · 2026-11-28 02:34 · 未翻译", row.Detail);
        Assert.Equal(0.5, row.Progress);
        Assert.True(row.IsSourceMissing);
    }

    [Fact]
    public void Delete_and_clear_reload_items()
    {
        var store = new MemoryHistory();
        var id = Add(store, "one.mkv");
        Add(store, "two.mkv");
        var vm = new RecentViewModel(store, new TestMediaAvailability(_ => true), TimeZoneInfo.Utc);
        vm.Reload();
        vm.Delete(id);
        Assert.Equal("two", Assert.Single(vm.Items).Title);
        vm.ClearAll();
        Assert.True(vm.IsEmpty);
    }

    [Theory]
    [InlineData(false, "所有观看记录和播放位置都会被删除，翻译缓存不受影响")]
    [InlineData(true, "所有观看记录和播放位置都会被删除，翻译缓存不受影响。只删除这台设备上的记录，服务器上的进度不变。")]
    public void Clear_text_mentions_the_server_only_when_connected(bool connected, string expected)
    {
        var states = new MediaServerStates();
        if (connected)
            states.Set(new(1, "test", "Jellyfin", ServerKind.Jellyfin, ServerState.Offline));
        var vm = new RecentViewModel(new MemoryHistory(), new TestMediaAvailability(_ => true), TimeZoneInfo.Utc, states: states);
        Assert.Equal(expected, vm.ClearText("这台设备"));
    }

    [Fact]
    public void Translation_text_per_status()
    {
        var store = new MemoryHistory();
        var id1 = Add(store, "a.mkv");
        var id2 = Add(store, "b.mkv");
        var id3 = Add(store, "c.mkv");
        var map = new Dictionary<string, string>
        {
            [id1] = "翻译中 40%",
            [id2] = "已翻译",
            [id3] = "部分翻译"
        };
        var vm = new RecentViewModel(store, new TestMediaAvailability(_ => true), TimeZoneInfo.Utc, id => map[id]);
        vm.Reload();
        var byId = vm.Items.ToDictionary(x => x.MediaId);
        Assert.EndsWith(" · 翻译中 40%", byId[id1].Detail);
        Assert.Equal("已翻译", byId[id2].TranslationText);
        Assert.EndsWith(" · 部分翻译", byId[id3].Detail);
    }

    [Fact]
    public void Items_carry_frame_thumbnail()
    {
        var store = new MemoryHistory();
        var id = Add(store, "thumb.mkv");
        var vm = new RecentViewModel(store, new TestMediaAvailability(_ => true), TimeZoneInfo.Utc, frameImage: mid => $@"E:\frames\{mid}.jpg");

        vm.Reload();

        Assert.Equal($@"E:\frames\{id}.jpg", Assert.Single(vm.Items).ImagePath);
    }

    [Fact]
    public void Server_item_shows_server_name_and_other_device()
    {
        var clock = new FixedClock();
        var item = new MediaItem("remote", "server://test/1", 1, clock.UtcNow, "Sample") { ServerId = 1 };
        var watch = new WatchRecord(item.Id, clock.UtcNow.AddHours(-1), TimeSpan.FromMinutes(1), TimeSpan.FromHours(1), false);
        var history = new ServerHistory(new(item, watch) { FromOtherDevice = true });
        var states = new MediaServerStates();
        states.Set(new(1, "test", "Jellyfin 家里", ServerKind.Jellyfin, ServerState.Online));
        var vm = new RecentViewModel(history, new TestMediaAvailability(_ => true), TimeZoneInfo.Utc, states: states, clock: clock);
        vm.Reload();
        var row = Assert.Single(vm.Items);
        Assert.Equal("Jellyfin 家里", row.ServerName);
        Assert.Contains("1 小时前", row.Detail);
        Assert.EndsWith("在其他设备上观看", row.Detail);
    }

    private sealed class ServerHistory(WatchHistoryEntry row) : IWatchHistoryRepository
    {
        public IReadOnlyList<WatchHistoryEntry> List() => [row];
        public WatchRecord? Find(string mediaId) => row.Record;
        public void Save(WatchRecord record) => throw new NotSupportedException();
        public void Delete(string mediaId, DateTimeOffset deletedUtc) => throw new NotSupportedException();
        public void Clear(DateTimeOffset deletedUtc) => throw new NotSupportedException();
    }

    private static string Add(MemoryHistory store, string name)
    {
        var id = store.GetOrAdd(new VideoIdentity(name, 1, DateTimeOffset.UnixEpoch)).Id;
        store.Save(new(id, new FixedClock().UtcNow, TimeSpan.FromMinutes(30), TimeSpan.FromHours(1), false));
        return id;
    }
}
