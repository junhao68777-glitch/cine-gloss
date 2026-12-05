using CineGloss.Core.Library;
using Xunit;

namespace CineGloss.Core.Tests.Library;

public sealed class FileNameIdentifierTests
{
    [Theory]
    [InlineData("Show.Name.S01E02.1080p.WEB-DL.x264.mkv", "tv:show name", 1, 2, null)]
    [InlineData("show_name.1x02.mkv", "tv:show name", 1, 2, null)]
    [InlineData("Show.2005.S01E01.mkv", "tv:show 2005", 1, 1, 2005)]
    [InlineData("Show.Name.S05E02.2015.2160p.WEB-DL.x265.mkv", "tv:show name", 5, 2, null)]
    [InlineData(@"Season 02\Show.Name.E05.mkv", "tv:show name", 2, 5, null)]
    [InlineData("Show (2005) S01E01.mkv", "tv:show 2005", 1, 1, null)]
    public void Identifies_episodes(string path, string key, int season, int episode, int? year)
    {
        var result = Assert.IsType<MediaIdentification>(FileNameIdentifier.Identify(path));
        Assert.Equal(MediaKind.Tv, result.Kind);
        Assert.Equal(key, result.SeriesKey);
        Assert.Equal(season, result.Season);
        Assert.Equal(episode, result.Episode);
        Assert.Equal(year, result.Year);
    }

    [Theory]
    [InlineData("Movie.Name.2019.1080p.BluRay.x264-GRP.mkv", "Movie Name", "movie:movie name 2019", 2019)]
    [InlineData("1917.2019.2160p.mkv", "1917", "movie:1917 2019", 2019)]
    [InlineData("2012.mkv", "2012", "movie:2012", null)]
    [InlineData("random clip.mkv", "random clip", "movie:random clip", null)]
    [InlineData("The.Martian.2015.mkv", "The Martian", "movie:the martian 2015", 2015)]
    [InlineData("The Martian (2015).mkv", "The Martian", "movie:the martian 2015", 2015)]
    [InlineData("The Martian [2015].mkv", "The Martian", "movie:the martian 2015", 2015)]
    [InlineData("The Martian (2015) 2160p WEB-DL.mkv", "The Martian", "movie:the martian 2015", 2015)]
    [InlineData("The Martian (2015) [1080p].mkv", "The Martian", "movie:the martian 2015", 2015)]
    [InlineData("Blade Runner 2049 (2017).mkv", "Blade Runner 2049", "movie:blade runner 2049 2017", 2017)]
    public void Identifies_movies(string path, string title, string key, int? year)
    {
        var result = Assert.IsType<MediaIdentification>(FileNameIdentifier.Identify(path));
        Assert.Equal(MediaKind.Movie, result.Kind);
        Assert.Equal(title, result.Title);
        Assert.Equal(key, result.SeriesKey);
        Assert.Equal(year, result.Year);
        Assert.Null(result.Season);
        Assert.Null(result.Episode);
    }

    [Fact]
    public void Rejects_mismatched_season() =>
        Assert.Null(FileNameIdentifier.Identify(@"Season 03\Show.Name.S02E05.mkv"));
}
