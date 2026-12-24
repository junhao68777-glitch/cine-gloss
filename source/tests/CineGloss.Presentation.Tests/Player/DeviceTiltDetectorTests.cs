using CineGloss.Presentation.Player.Touch;

namespace CineGloss.Presentation.Tests.Player;

public sealed class DeviceTiltDetectorTests
{
    [Fact]
    public void Flat_device_has_no_orientation()
    {
        // Recorded on a tablet lying on a desk.
        var detector = new DeviceTiltDetector();
        Assert.Null(detector.Update(0.55, -0.34, 0));
        Assert.Null(detector.Update(0.56, -0.33, 5000));
    }

    [Fact]
    public void Frozen_readings_are_ignored()
    {
        // What a Xiaomi tablet lying flat reports to an app that requested portrait.
        var detector = new DeviceTiltDetector();
        for (var time = 0; time <= 5000; time += 100)
            Assert.Null(detector.Update(0, 9.80665, time));
    }

    [Theory]
    [InlineData(0, 8, false)]
    [InlineData(-8, 1, true)]
    public void Raised_device_reports_after_settling(double x, double y, bool landscape)
    {
        var detector = new DeviceTiltDetector();
        Assert.Null(detector.Update(x, y, 0));
        Assert.Null(detector.Update(x, y + 0.01, 499));
        Assert.Equal(landscape, detector.Update(x, y, 500));
    }

    [Fact]
    public void Turning_or_diagonal_restarts_settling()
    {
        var detector = new DeviceTiltDetector();
        detector.Update(0, 8, 0);
        Assert.Null(detector.Update(6, 6, 600));
        Assert.Null(detector.Update(8, 0.01, 700));
        Assert.Equal(true, detector.Update(8, 0, 1200));
    }
}
