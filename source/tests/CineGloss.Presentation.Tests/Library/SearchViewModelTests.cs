using CineGloss.Core.Library;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Library;

public sealed class SearchViewModelTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Blank_query_has_no_results()
    {
        var repo = new FakeLibraryRepository();
        repo.AddTitle(MakeTitle(1, MediaKind.Movie, "Alpha", 2019));
        var vm = new SearchViewModel(repo, new LibraryImages(@"E:\p", @"E:\f", _ => true));

        vm.Query = "   ";

        Assert.Empty(vm.Results);
        Assert.Equal(string.Empty, vm.StatusText);
    }

    [Fact]
    public void No_match_says_not_found()
    {
        var repo = new FakeLibraryRepository();
        repo.AddTitle(MakeTitle(1, MediaKind.Movie, "Alpha", 2019));
        var vm = new SearchViewModel(repo, new LibraryImages(@"E:\p", @"E:\f", _ => true));

        vm.Query = "zzz";

        Assert.Empty(vm.Results);
        Assert.Equal("没有找到", vm.StatusText);
    }

    [Fact]
    public void Result_detail_shows_kind_and_year()
    {
        var repo = new FakeLibraryRepository();
        repo.AddTitle(MakeTitle(1, MediaKind.Movie, "Alpha", 2019));
        repo.AddTitle(MakeTitle(2, MediaKind.Movie, "Gamma", null));
        repo.AddTitle(MakeTitle(3, MediaKind.Tv, "Sample Show", 2015));
        var vm = new SearchViewModel(repo, new LibraryImages(@"E:\p", @"E:\f", _ => true));

        vm.Query = "Alpha";
        Assert.Equal("电影 · 2019", Assert.Single(vm.Results).Detail);

        vm.Query = "Gamma";
        Assert.Equal("电影", Assert.Single(vm.Results).Detail);

        vm.Query = "Sample";
        Assert.Equal("电视剧 · 2015", Assert.Single(vm.Results).Detail);
    }

    [Fact]
    public void Refresh_updates_results_and_keeps_the_query()
    {
        var repo = new FakeLibraryRepository();
        repo.AddTitle(MakeTitle(1, MediaKind.Movie, "Alpha", 2019));
        var vm = new SearchViewModel(repo, new LibraryImages(@"E:\p", @"E:\f", _ => true));
        vm.Query = "Alpha";
        repo.AddTitle(MakeTitle(2, MediaKind.Movie, "Alpha Two", 2020));

        vm.Refresh();

        Assert.Equal("Alpha", vm.Query);
        Assert.Equal(2, vm.Results.Count);
    }

    private static LibraryTitleDetail MakeTitle(long id, MediaKind kind, string title, int? year)
    {
        var summary = new LibraryTitleSummary(id, kind, title, year, T0, 1, []);
        return new LibraryTitleDetail(summary, [new LibraryFileEntry($"m{id}", $@"D:\{title}.mkv", null, null, T0)]);
    }
}
