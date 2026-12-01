using CineGloss.Core.Library;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Library;

public sealed class PosterWallViewModelTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
    private static readonly VideoTranslationStatus Untranslated = new(VideoTranslationState.NotTranslated, 0, 0, false);

    [Fact]
    public void Default_sort_is_added_time_descending()
    {
        var repo = new FakeLibraryRepository();
        repo.AddTitle(MakeMovie(1, "Alpha", 2019, T0));
        repo.AddTitle(MakeMovie(2, "Beta", 2021, T0.AddMinutes(10)));
        var vm = new PosterWallViewModel(MediaKind.Movie, repo, new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);

        vm.Reload();

        Assert.Equal([2L, 1L], vm.Items.Select(i => i.TitleId).ToArray());
    }

    [Fact]
    public void Title_sort_uses_chinese_culture()
    {
        var repo = new FakeLibraryRepository();
        repo.AddTitle(MakeMovie(1, "银河护卫队", 2014, T0));
        repo.AddTitle(MakeMovie(2, "阿凡达", 2009, T0.AddMinutes(1)));
        repo.AddTitle(MakeMovie(3, "盗梦空间", 2010, T0.AddMinutes(2)));
        var vm = new PosterWallViewModel(MediaKind.Movie, repo, new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);
        vm.Reload();

        vm.Sort = PosterSort.Title;

        Assert.Equal(["阿凡达", "盗梦空间", "银河护卫队"], vm.Items.Select(i => i.Title).ToArray());
    }

    [Fact]
    public void Year_and_rating_sort_descending_with_missing_last()
    {
        var repo = new FakeLibraryRepository();
        repo.AddTitle(MakeMovie(1, "NoYearNoRating", null, T0, rating: null));
        repo.AddTitle(MakeMovie(2, "Mid", 2018, T0.AddMinutes(1), rating: 7.5));
        repo.AddTitle(MakeMovie(3, "High", 2022, T0.AddMinutes(2), rating: 9.1));
        var vm = new PosterWallViewModel(MediaKind.Movie, repo, new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);
        vm.Reload();

        vm.Sort = PosterSort.Year;
        Assert.Equal([3L, 2L, 1L], vm.Items.Select(i => i.TitleId).ToArray());

        vm.Sort = PosterSort.Rating;
        Assert.Equal([3L, 2L, 1L], vm.Items.Select(i => i.TitleId).ToArray());
    }

    [Fact]
    public void Unmatched_title_subtitle_says_unmatched()
    {
        var repo = new FakeLibraryRepository();
        repo.AddTitle(MakeMovie(1, "Gamma", null, T0, matched: false, frameFile: "m1.jpg"));
        var vm = new PosterWallViewModel(MediaKind.Movie, repo, new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);
        vm.Reload();

        var card = Assert.Single(vm.Items);
        Assert.Equal("未匹配资料", card.Subtitle);
        Assert.Equal(@"E:\f\m1.jpg", card.ImagePath);
        Assert.Null(card.RatingText);
    }

    [Fact]
    public void Matched_title_shows_release_date_and_rating()
    {
        var repo = new FakeLibraryRepository();
        repo.AddTitle(MakeMovie(1, "示例", 2015, T0, matched: true, releaseDate: "2015-04-12", rating: 8.4, posterFile: "p1.jpg"));
        var vm = new PosterWallViewModel(MediaKind.Movie, repo, new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);
        vm.Reload();

        var card = Assert.Single(vm.Items);
        Assert.Equal("2015", card.Subtitle);
        Assert.Equal("8.4", card.RatingText);
        Assert.Equal(@"E:\p\p1.jpg", card.ImagePath);
    }

    [Fact]
    public void Subtitle_shows_year_with_runtime_or_season_count()
    {
        var movie = new LibraryTitleSummary(1, MediaKind.Movie, "环太平洋", 2013, T0, 1, []) { IsMatched = true, RuntimeMinutes = 131 };
        var show = new LibraryTitleSummary(2, MediaKind.Tv, "权力的游戏", null, T0, 1, [5]) { IsMatched = true, ReleaseDate = "2011-04-17", SeasonCount = 8 };
        var local = show with { SeasonCount = null };

        Assert.Equal("2013 · 2 小时 11 分", PosterWallViewModel.FormatSubtitle(movie));
        Assert.Equal("2011 · 8 季", PosterWallViewModel.FormatSubtitle(show));
        Assert.Equal("2011 · 1 季", PosterWallViewModel.FormatSubtitle(local));
    }

    private static LibraryTitleDetail MakeMovie(long id, string title, int? year, DateTimeOffset added,
        bool matched = false, string? releaseDate = null, double? rating = null, string? posterFile = null, string? frameFile = null)
    {
        var summary = new LibraryTitleSummary(id, MediaKind.Movie, title, year, added, 1, [])
        {
            IsMatched = matched,
            ReleaseDate = releaseDate,
            Rating = rating,
            PosterFile = posterFile,
            FrameFile = frameFile
        };
        return new LibraryTitleDetail(summary, [new LibraryFileEntry($"m{id}", $@"D:\{title}.mkv", null, null, added)]);
    }
}
