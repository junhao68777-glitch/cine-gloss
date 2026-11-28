using CineGloss.Presentation.Player.Subtitles;

namespace CineGloss.Presentation.Tests.Player;

public sealed class SubtitleClockTests
{
    [Fact]
    public void Interpolates_while_playing()
    {
        var now = TimeSpan.Zero;
        var clock = new SubtitleClock(() => now);
        clock.Update(TimeSpan.FromSeconds(10), 1, paused: false);
        now = TimeSpan.FromMilliseconds(40);
        Assert.Equal(TimeSpan.FromMilliseconds(10040), clock.Now);
    }

    [Fact]
    public void Scales_with_speed()
    {
        var now = TimeSpan.Zero;
        var clock = new SubtitleClock(() => now);
        clock.Update(TimeSpan.FromSeconds(10), 1.5, paused: false);
        now = TimeSpan.FromMilliseconds(40);
        Assert.Equal(TimeSpan.FromMilliseconds(10060), clock.Now);
    }

    [Fact]
    public void Holds_while_paused()
    {
        var now = TimeSpan.Zero;
        var clock = new SubtitleClock(() => now);
        clock.Update(TimeSpan.FromSeconds(10), 1, paused: true);
        now = TimeSpan.FromSeconds(5);
        Assert.Equal(TimeSpan.FromSeconds(10), clock.Now);
    }

    [Fact]
    public void Caps_at_one_second_past_last_update()
    {
        var now = TimeSpan.Zero;
        var clock = new SubtitleClock(() => now);
        clock.Update(TimeSpan.FromSeconds(10), 1, paused: false);
        now = TimeSpan.FromSeconds(3);
        Assert.Equal(TimeSpan.FromSeconds(11), clock.Now);
    }

    [Fact]
    public void New_update_resets_base()
    {
        var now = TimeSpan.Zero;
        var clock = new SubtitleClock(() => now);
        clock.Update(TimeSpan.FromSeconds(10), 1, paused: false);
        now = TimeSpan.FromMilliseconds(500);
        clock.Update(TimeSpan.FromSeconds(20), 1, paused: false);
        now = TimeSpan.FromMilliseconds(550);
        Assert.Equal(TimeSpan.FromMilliseconds(20050), clock.Now);
    }
}
