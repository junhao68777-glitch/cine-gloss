using CineGloss.Presentation.Library;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Library;

public sealed class ReloadThrottleTests
{
    [Fact]
    public void Coalesces_requests_within_interval()
    {
        var timers = new ManualTimerFactory();
        var reloads = 0;
        using var throttle = new ReloadThrottle(timers, TimeSpan.FromSeconds(1), () => reloads++);

        for (var i = 0; i < 5; i++)
            throttle.Request();
        Assert.Equal(0, reloads);

        timers.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, reloads);

        throttle.Request();
        timers.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(2, reloads);
    }
}
