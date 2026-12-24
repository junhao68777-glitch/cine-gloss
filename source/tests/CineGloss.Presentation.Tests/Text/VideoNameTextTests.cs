using CineGloss.Core.Library;
using CineGloss.Presentation.Text;

namespace CineGloss.Presentation.Tests.Text;

public sealed class VideoNameTextTests
{
    [Fact]
    public void Bound_tv_episode_formats_season_and_episode()
    {
        var item = new MediaItem("m1", "/tmp/show.mkv", 0, DateTimeOffset.UnixEpoch, "RawName")
        {
            Binding = new TitleBinding(1, MediaKind.Tv, null, "最后的守灯人", null, null, []),
            Identification = new MediaIdentification(MediaKind.Tv, "FallbackTitle", null, 1, 3, "ep")
        };
        Assert.Equal("最后的守灯人 第 1 季 第 3 集", VideoNameText.For(item, "job-title"));
    }

    [Fact]
    public void Unbound_item_uses_identified_title()
    {
        var item = new MediaItem("m1", "/tmp/show.mkv", 0, DateTimeOffset.UnixEpoch, "RawName")
        {
            Identification = new MediaIdentification(MediaKind.Tv, "The Keeper", null, 2, 5, "ep")
        };
        Assert.Equal("The Keeper 第 2 季 第 5 集", VideoNameText.For(item, "job-title"));
    }

    [Fact]
    public void Movie_returns_title_only()
    {
        var item = new MediaItem("m1", "/tmp/movie.mkv", 0, DateTimeOffset.UnixEpoch, "RawMovie")
        {
            Binding = new TitleBinding(1, MediaKind.Movie, null, "沙丘", null, null, []),
            Identification = new MediaIdentification(MediaKind.Movie, "Dune", 2021, null, null, "movie")
        };
        Assert.Equal("沙丘", VideoNameText.For(item, "job-title"));
    }

    [Fact]
    public void Null_item_uses_fallback()
    {
        Assert.Equal("job-title", VideoNameText.For(null, "job-title"));
    }
}
