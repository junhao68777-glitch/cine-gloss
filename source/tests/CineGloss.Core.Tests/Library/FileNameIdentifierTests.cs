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

    [Theory]
    [InlineData(@"D:\迅雷云盘\今天是太阳雨\S01E01.1080p.HD国语内封中字无水印[最新电影www.dyg7.com].mkv", "今天是太阳雨", "tv:今天是太阳雨", 1, 1)]
    [InlineData(@"D:\剧\狂飙\第01集.mkv", "狂飙", "tv:狂飙", 1, 1)]
    [InlineData(@"D:\剧\狂飙.EP01.mkv", "狂飙", "tv:狂飙", 1, 1)]
    [InlineData(@"D:\剧\狂飙S01E02.mkv", "狂飙", "tv:狂飙", 1, 2)]
    [InlineData(@"D:\剧\狂飙 第一季 第十二集.mkv", "狂飙", "tv:狂飙", 1, 12)]
    [InlineData(@"D:\剧\某剧 第2季 第3集.mkv", "某剧", "tv:某剧", 2, 3)]
    [InlineData(@"D:\剧\【高清剧集网】狂飙.S01E03.2160p.WEB-DL.mkv", "狂飙", "tv:狂飙", 1, 3)]
    [InlineData(@"D:\剧\某剧\第二季\EP05.mkv", "某剧", "tv:某剧", 2, 5)]
    [InlineData(@"D:\剧\某剧\S02\S02E05.mkv", "某剧", "tv:某剧", 2, 5)]
    [InlineData(@"D:\剧\某剧 (2023)\第05集.mkv", "某剧", "tv:某剧", 1, 5)]
    public void Identifies_chinese_episodes(string path, string title, string key, int season, int episode)
    {
        var result = Assert.IsType<MediaIdentification>(FileNameIdentifier.Identify(path));
        Assert.Equal(MediaKind.Tv, result.Kind);
        Assert.Equal(title, result.Title);
        Assert.Equal(key, result.SeriesKey);
        Assert.Equal(season, result.Season);
        Assert.Equal(episode, result.Episode);
    }

    [Fact]
    public void Uses_folder_title()
    {
        var gameOfThrones = Assert.IsType<MediaIdentification>(FileNameIdentifier.Identify(
            @"D:\x\【高清剧集网发布 www.DDHDTV.com】权力的游戏 第五季[全10集][简繁英字幕].Game.of.Thrones.S05.2015.2160p.HMAX.WEB-DL.x265.HDR.DDP5.1.Atmos-ZeroTV\S05E02.mkv"));
        Assert.Equal("权力的游戏", gameOfThrones.Title);
        Assert.Equal("tv:权力的游戏", gameOfThrones.SeriesKey);
        Assert.Equal(5, gameOfThrones.Season);
        Assert.Equal(2, gameOfThrones.Episode);

        var withYear = Assert.IsType<MediaIdentification>(FileNameIdentifier.Identify(@"D:\某剧 (2023)\第05集.mkv"));
        Assert.Equal(2023, withYear.Year);
    }

    [Fact]
    public void Keeps_english_title_from_file_name()
    {
        var result = Assert.IsType<MediaIdentification>(FileNameIdentifier.Identify(
            @"D:\x\【高清剧集网发布 www.DDHDTV.com】权力的游戏 第五季[全10集][简繁英字幕].Game.of.Thrones.S05.2015.2160p.HMAX.WEB-DL.x265.HDR.DDP5.1.Atmos-ZeroTV\Game.of.Thrones.S05E02.2015.2160p.mkv"));
        Assert.Equal("tv:game of thrones", result.SeriesKey);
    }

    [Theory]
    [InlineData("流浪地球2 (2023).mkv")]
    [InlineData("[某组] 流浪地球2 [2023].mkv")]
    [InlineData("流浪地球2.2023.1080p.HD国语中字.mkv")]
    public void Identifies_chinese_movies(string path)
    {
        var result = Assert.IsType<MediaIdentification>(FileNameIdentifier.Identify(path));
        Assert.Equal(MediaKind.Movie, result.Kind);
        Assert.Equal("流浪地球2", result.Title);
        Assert.Equal("movie:流浪地球2 2023", result.SeriesKey);
        Assert.Equal(2023, result.Year);
    }

    [Theory]
    [InlineData(@"D:\剧\某剧\第二季\某剧.S01E05.mkv")]
    [InlineData(@"D:\剧\某剧\S03\第一季 第5集.mkv")]
    public void Rejects_mismatched_chinese_season(string path) =>
        Assert.Null(FileNameIdentifier.Identify(path));

    [Fact]
    public void Rejects_episode_without_any_title() =>
        Assert.Null(FileNameIdentifier.Identify(@"D:\S01E01.mkv"));

    [Fact]
    public void Identifies_local_addresses_without_using_grant_number()
    {
        var tv = Assert.IsType<MediaIdentification>(FileNameIdentifier.Identify("cinegloss-local://12/狂飙/E01.mkv"));
        Assert.Equal(MediaKind.Tv, tv.Kind);
        Assert.Equal("狂飙", tv.Title);
        Assert.Equal(1, tv.Episode);

        var movie = Assert.IsType<MediaIdentification>(FileNameIdentifier.Identify("cinegloss-local://2024/Dune.mkv"));
        Assert.Equal(MediaKind.Movie, movie.Kind);
        Assert.Equal("Dune", movie.Title);
        Assert.Null(movie.Year);
    }

    [Fact]
    public void Version_is_3() => Assert.Equal(3, FileNameIdentifier.Version);
}
