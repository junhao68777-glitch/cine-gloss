using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.Playback;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Library;

public sealed class HomeViewModelTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
    private static readonly VideoTranslationStatus Untranslated = new(VideoTranslationState.NotTranslated, 0, 0, false);

    [Fact]
    public void Empty_when_no_roots()
    {
        var repo = new FakeLibraryRepository();
        var history = new MemoryHistory();
        var vm = new HomeViewModel(repo, history, history, new LibraryImages(@"E:\p", @"E:\f", _ => true),
            _ => Untranslated, new TestMediaAvailability(_ => true), TimeZoneInfo.Utc);

        vm.Reload();

        Assert.True(vm.IsLibraryEmpty);
        Assert.Empty(vm.ContinueWatching);
    }

    [Fact]
    public void Continue_excludes_missing_sources_and_formats_episode()
    {
        var repo = new FakeLibraryRepository();
        repo.Roots.Add(new LibraryRoot(1, @"D:\Media", 2, T0));
        var store = new FakeMediaHistory();
        store.Add(new MediaItem("m1", @"D:\Media\Game.of.Thrones.S05E02.mkv", 100, T0, "Game.of.Thrones.S05E02")
        {
            Identification = new MediaIdentification(MediaKind.Tv, "Game of Thrones", null, 5, 2, "tv:game of thrones")
        }, new WatchRecord("m1", T0.AddMinutes(10), new TimeSpan(0, 12, 34), TimeSpan.FromMinutes(55), false));
        store.Add(new MediaItem("m2", @"D:\Media\Alpha.2019.mkv", 100, T0, "Alpha.2019")
        {
            Identification = new MediaIdentification(MediaKind.Movie, "Alpha", 2019, null, null, "movie:alpha 2019")
        }, new WatchRecord("m2", T0.AddMinutes(5), new TimeSpan(0, 12, 34), TimeSpan.FromMinutes(90), false));
        store.Add(new MediaItem("m3", @"D:\Media\Missing.mkv", 100, T0, "Missing"),
            new WatchRecord("m3", T0.AddMinutes(15), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(90), false));

        var vm = new HomeViewModel(repo, store, store, new LibraryImages(@"E:\p", @"E:\f", _ => true),
            _ => Untranslated, new TestMediaAvailability(p => !p.Contains("Missing")), TimeZoneInfo.Utc);

        vm.Reload();

        Assert.False(vm.IsLibraryEmpty);
        Assert.Equal(2, vm.ContinueWatching.Count);
        Assert.Equal("第 5 季 第 2 集", vm.ContinueWatching[0].Detail);
        Assert.Equal("剩 43 分钟", vm.ContinueWatching[0].Footer);
        Assert.Equal("", vm.ContinueWatching[1].Detail);
        Assert.Equal("剩 78 分钟", vm.ContinueWatching[1].Footer);

        Assert.Equal(2, vm.Hero.Count);
        var hero = vm.Hero[0];
        Assert.Equal("继续观看", hero.Eyebrow);
        Assert.Equal("Game of Thrones", hero.BigTitle);
        Assert.True(hero.CanPlay);
        Assert.Equal(["第 5 季 第 2 集"], hero.Meta);
        Assert.Equal("剩 43 分钟", hero.Remaining);
        Assert.Equal(@"E:\f\m1.jpg", hero.ImagePath);
    }

    [Fact]
    public void Continue_and_hero_use_saved_frame_or_media_id()
    {
        var repo = new FakeLibraryRepository();
        repo.Roots.Add(new LibraryRoot(1, @"D:\Media", 2, T0));
        var store = new FakeMediaHistory();
        store.Add(new MediaItem("remote", "server:test", 100, T0, "Remote") { FrameFile = "srv-test-frame-v1.jpg" },
            new WatchRecord("remote", T0.AddMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(90), false));
        store.Add(new MediaItem("local", @"D:\Media\Local.mkv", 100, T0, "Local"),
            new WatchRecord("local", T0, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(90), false));
        var vm = new HomeViewModel(repo, store, store, new LibraryImages(@"E:\p", @"E:\f", _ => true),
            _ => Untranslated, new TestMediaAvailability(_ => true), TimeZoneInfo.Utc);

        vm.Reload();

        string[] expected = [@"E:\f\srv-test-frame-v1.jpg", @"E:\f\local.jpg"];
        Assert.Equal(expected, vm.ContinueWatching.Select(card => card.ImagePath));
        Assert.Equal(expected, vm.Hero.Select(hero => hero.ImagePath));
    }

    [Fact]
    public void Hero_falls_back_to_recently_added_titles()
    {
        var repo = new FakeLibraryRepository();
        repo.Roots.Add(new LibraryRoot(1, @"D:\Media", 2, T0));
        var summary = new LibraryTitleSummary(1, MediaKind.Movie, "环太平洋", 2013, T0, 1, [])
        {
            OriginalTitle = "Pacific Rim",
            Rating = 6.95,
            IsMatched = true
        };
        repo.AddTitle(new LibraryTitleDetail(summary, [new LibraryFileEntry("m1", @"D:\Media\Pacific.Rim.mkv", null, null, T0)])
        {
            Genres = ["动作", "科幻", "冒险"],
            BackdropFile = "b.jpg",
            LogoFile = "l.png"
        });
        var history = new FakeMediaHistory();
        var vm = new HomeViewModel(repo, history, history, new LibraryImages(@"E:\p", @"E:\f", _ => true),
            _ => Untranslated, new TestMediaAvailability(_ => true), TimeZoneInfo.Utc);

        vm.Reload();

        var hero = Assert.Single(vm.Hero);
        Assert.Equal("最近添加", hero.Eyebrow);
        Assert.Equal("Pacific Rim", hero.BigTitle);
        Assert.Equal("环太平洋", hero.LocalTitle);
        Assert.False(hero.CanPlay);
        Assert.Equal(1, hero.TitleId);
        Assert.Equal(@"E:\p\l.png", hero.LogoPath);
        Assert.Equal(@"E:\p\b.jpg", hero.ImagePath);
        Assert.Equal(["2013", "动作 / 科幻", "★ 7.0"], hero.Meta);
    }

    [Fact]
    public void Rows_are_limited_to_twenty_recent_titles()
    {
        var repo = new FakeLibraryRepository();
        repo.Roots.Add(new LibraryRoot(1, @"D:\Media", 25, T0));
        for (var i = 1; i <= 25; i++)
        {
            var summary = new LibraryTitleSummary(i, MediaKind.Movie, $"Movie {i}", 2020, T0.AddMinutes(i), 1, []);
            repo.AddTitle(new LibraryTitleDetail(summary, [new LibraryFileEntry($"m{i}", $@"D:\Media\m{i}.mkv", null, null, T0.AddMinutes(i))]));
        }

        var history = new MemoryHistory();
        var vm = new HomeViewModel(repo, history, history, new LibraryImages(@"E:\p", @"E:\f", _ => true),
            _ => Untranslated, new TestMediaAvailability(_ => true), TimeZoneInfo.Utc);

        vm.Reload();

        Assert.Equal(20, vm.RecentMovies.Count);
        Assert.Equal(25L, vm.RecentMovies[0].TitleId);
    }

    private sealed class FakeMediaHistory : IWatchHistoryRepository, IMediaItemRepository
    {
        private readonly Dictionary<string, MediaItem> items = [];
        private readonly Dictionary<string, WatchRecord> records = [];

        public void Add(MediaItem item, WatchRecord record)
        {
            items[item.Id] = item;
            records[item.Id] = record;
        }

        public MediaItem GetOrAdd(VideoIdentity identity) => throw new NotImplementedException();
        public MediaItem? Find(string id) => items.TryGetValue(id, out var item) ? item : null;
        public MediaItem? FindByPath(string path) => items.Values.FirstOrDefault(i => string.Equals(i.Path, path, StringComparison.OrdinalIgnoreCase));
        public IReadOnlyList<MediaItem> ListLocal(string fileName, long size) => [];
        public void MoveTo(string mediaId, string path) { }
        public void Save(WatchRecord record) => records[record.MediaId] = record;
        public WatchRecord? Find(string mediaId, bool _) => FindRecord(mediaId);
        WatchRecord? IWatchHistoryRepository.Find(string mediaId) => FindRecord(mediaId);
        private WatchRecord? FindRecord(string mediaId) => records.TryGetValue(mediaId, out var r) ? r : null;
        public IReadOnlyList<WatchHistoryEntry> List() =>
            records.Values.OrderByDescending(r => r.LastWatchedUtc).Select(r => new WatchHistoryEntry(items[r.MediaId], r)).ToArray();
        public void Delete(string mediaId, DateTimeOffset deletedUtc) => records.Remove(mediaId);
        public void Clear(DateTimeOffset deletedUtc) => records.Clear();
    }
}
