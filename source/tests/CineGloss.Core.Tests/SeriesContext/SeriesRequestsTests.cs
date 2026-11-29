using CineGloss.Core.Library;
using CineGloss.Core.SeriesContext;
using Xunit;

namespace CineGloss.Core.Tests.SeriesContext;

public sealed class SeriesRequestsTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Bound_title_uses_tmdb_key_with_file_name_fallback()
    {
        var item = new MediaItem("m1", @"D:\TV\Game.of.Thrones.S05E02.mkv", 100, BaseTime, "Game.of.Thrones.S05E02")
        {
            Identification = new MediaIdentification(MediaKind.Tv, "Game of Thrones", null, 5, 2, "tv:game of thrones"),
            Binding = new TitleBinding(1, MediaKind.Tv, 1399, "权力的游戏", "Game of Thrones", "冰与火之歌", ["Jon Snow", "Arya Stark"])
        };

        var request = SeriesRequests.From(item);

        Assert.NotNull(request);
        Assert.Equal("tmdb:tv:1399", request.SeriesKey);
        Assert.Equal("tv:game of thrones", request.FallbackSeriesKey);
        Assert.NotNull(request.Facts);
        Assert.Equal("权力的游戏", request.Facts.Title);
        Assert.Equal("Game of Thrones", request.Facts.OriginalTitle);
        Assert.Equal("冰与火之歌", request.Facts.Overview);
        Assert.Equal(["Jon Snow", "Arya Stark"], request.Facts.Characters);
    }

    [Fact]
    public void Unbound_title_keeps_file_name_key()
    {
        var item = new MediaItem("m1", @"D:\TV\Sample.Show.S01E01.mkv", 100, BaseTime, "Sample.Show.S01E01")
        {
            Identification = new MediaIdentification(MediaKind.Tv, "Sample Show", null, 1, 1, "tv:sample show"),
            Binding = new TitleBinding(1, MediaKind.Tv, null, "Sample Show", null, null, [])
        };

        var request = SeriesRequests.From(item);

        Assert.NotNull(request);
        Assert.Equal("tv:sample show", request.SeriesKey);
        Assert.Null(request.FallbackSeriesKey);
        Assert.Null(request.Facts);
    }

    [Fact]
    public void Unidentified_item_has_no_request()
    {
        var item = new MediaItem("m1", @"D:\Season 2\Show.S01E03.mkv", 100, BaseTime, "Show.S01E03");
        Assert.Null(SeriesRequests.From(item));
        Assert.Null(SeriesRequests.From(null));
    }
}
