using CineGloss.Core.Playback;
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
        var vm = new RecentViewModel(store, _ => false, zone);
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
        var vm = new RecentViewModel(store, _ => true, TimeZoneInfo.Utc);
        vm.Reload();
        vm.Delete(id);
        Assert.Equal("two", Assert.Single(vm.Items).Title);
        vm.ClearAll();
        Assert.True(vm.IsEmpty);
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
        var vm = new RecentViewModel(store, _ => true, TimeZoneInfo.Utc, id => map[id]);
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
        var vm = new RecentViewModel(store, _ => true, TimeZoneInfo.Utc, frameImage: mid => $@"E:\frames\{mid}.jpg");

        vm.Reload();

        Assert.Equal($@"E:\frames\{id}.jpg", Assert.Single(vm.Items).ImagePath);
    }

    private static string Add(MemoryHistory store, string name)
    {
        var id = store.GetOrAdd(new VideoIdentity(name, 1, DateTimeOffset.UnixEpoch)).Id;
        store.Save(new(id, new FixedClock().UtcNow, TimeSpan.FromMinutes(30), TimeSpan.FromHours(1), false));
        return id;
    }
}
