using CineGloss.Core.Library;
using CineGloss.Core.Playback;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Library;

public sealed class TitleDetailViewModelTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
    private static readonly VideoTranslationStatus Untranslated = new(VideoTranslationState.NotTranslated, 0, 0, false);

    [Fact]
    public void Unwatched_show_plays_first_episode()
    {
        var repo = new FakeLibraryRepository();
        repo.AddTitle(MakeShow());
        var vm = new TitleDetailViewModel(1, repo, new MemoryHistory(), new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);

        vm.Reload();

        Assert.True(vm.Exists);
        Assert.Equal("播放 第 1 季 第 1 集", vm.PrimaryLabel);
        Assert.Equal(new PlayAction("e1", @"D:\TV\S01E01.mkv", true), vm.Primary);
        Assert.Null(vm.FromStart);
    }

    [Fact]
    public void Partly_watched_episode_continues()
    {
        var repo = new FakeLibraryRepository();
        repo.AddTitle(MakeShow());
        var history = new MemoryHistory();
        history.Save(new WatchRecord("e2", T0.AddMinutes(5), new TimeSpan(0, 12, 34), TimeSpan.FromMinutes(45), false));
        var vm = new TitleDetailViewModel(1, repo, history, new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);

        vm.Reload();

        Assert.Equal("继续播放 第 1 季 第 2 集 12:34", vm.PrimaryLabel);
        Assert.Equal(new PlayAction("e2", @"D:\TV\S01E02.mkv", false), vm.Primary);
        Assert.Equal(new PlayAction("e2", @"D:\TV\S01E02.mkv", true), vm.FromStart);
    }

    [Fact]
    public void Completed_target_plays_from_start()
    {
        var repo = new FakeLibraryRepository();
        repo.AddTitle(MakeShow());
        var history = new MemoryHistory();
        history.Save(new WatchRecord("e2", T0.AddMinutes(5), TimeSpan.FromMinutes(44), TimeSpan.FromMinutes(45), true));
        var vm = new TitleDetailViewModel(1, repo, history, new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);

        vm.Reload();

        Assert.Equal("播放 第 1 季 第 2 集", vm.PrimaryLabel);
        Assert.Equal(new PlayAction("e2", @"D:\TV\S01E02.mkv", true), vm.Primary);
        Assert.Null(vm.FromStart);
    }

    [Fact]
    public void Movie_labels_omit_episode()
    {
        var repo = new FakeLibraryRepository();
        var summary = new LibraryTitleSummary(2, MediaKind.Movie, "Alpha", 2019, T0, 1, []);
        repo.AddTitle(new LibraryTitleDetail(summary, [new LibraryFileEntry("m1", @"D:\Movies\Alpha.mkv", null, null, T0)]));
        var history = new MemoryHistory();
        history.Save(new WatchRecord("m1", T0.AddMinutes(5), TimeSpan.FromMinutes(45), TimeSpan.FromMinutes(130), false));
        var vm = new TitleDetailViewModel(2, repo, history, new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);

        vm.Reload();

        Assert.Equal("继续播放 45:00", vm.PrimaryLabel);
        Assert.Equal(new PlayAction("m1", @"D:\Movies\Alpha.mkv", true), vm.FromStart);
    }

    [Fact]
    public void Info_line_joins_rating_year_genres_runtime_status()
    {
        var repo = new FakeLibraryRepository();
        var summary = new LibraryTitleSummary(2, MediaKind.Movie, "Alpha", 2019, T0, 1, [])
        {
            Rating = 8.4,
            IsMatched = true
        };
        repo.AddTitle(new LibraryTitleDetail(summary, [new LibraryFileEntry("m1", @"D:\Movies\Alpha.mkv", null, null, T0)])
        {
            Genres = ["剧情", "科幻"],
            RuntimeMinutes = 130
        });
        var vm = new TitleDetailViewModel(2, repo, new MemoryHistory(), new LibraryImages(@"E:\p", @"E:\f", _ => true),
            _ => new VideoTranslationStatus(VideoTranslationState.Translated, 100, 100, false));

        vm.Reload();

        Assert.Equal("8.4 · 2019 · 剧情／科幻 · 2 小时 10 分 · 已翻译", vm.InfoLine);

        var showSummary = new LibraryTitleSummary(3, MediaKind.Tv, "Sample", 2015, T0, 2, [1, 2]) { Rating = 9.0 };
        repo.AddTitle(new LibraryTitleDetail(showSummary, [new LibraryFileEntry("s1", @"D:\TV\S01E01.mkv", 1, 1, T0)]) { SeasonCount = 5 });
        var showVm = new TitleDetailViewModel(3, repo, new MemoryHistory(), new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);
        showVm.Reload();
        Assert.Equal("9.0 · 2015 · 共 5 季 · 未翻译", showVm.InfoLine);
    }

    private static LibraryTitleDetail MakeShow()
    {
        var summary = new LibraryTitleSummary(1, MediaKind.Tv, "Sample Show", 2015, T0, 2, [1]);
        return new LibraryTitleDetail(summary, [
            new LibraryFileEntry("e1", @"D:\TV\S01E01.mkv", 1, 1, T0),
            new LibraryFileEntry("e2", @"D:\TV\S01E02.mkv", 1, 2, T0.AddMinutes(1))
        ]);
    }
}
