using CineGloss.Presentation.Player.Touch;
using Xunit;

namespace CineGloss.Presentation.Tests.Player;

public sealed class PlayerGestureClassifierTests
{
    private readonly PlayerGestureClassifier classifier = new(new(800, 400));

    [Fact]
    public void Edge_touch_is_left_to_system()
    {
        Assert.Empty(classifier.Down(10, 200, 0));
        Assert.Empty(classifier.Move(310, 200, 100));
        Assert.Empty(classifier.Up(310, 200, 150));
        Assert.Empty(classifier.Tick(501));
    }

    [Fact]
    public void Direction_locks_after_14dp()
    {
        classifier.Down(200, 100, 0);
        Assert.Empty(classifier.Move(213, 100, 10));
        Assert.Equal(PlayerGestureKind.SeekDrag, Assert.Single(classifier.Move(215, 100, 20)).Kind);
        Assert.Equal(PlayerGestureKind.SeekDrag, Assert.Single(classifier.Move(215, 300, 30)).Kind);
    }

    [Fact]
    public void Seek_full_width_is_90s()
    {
        classifier.Down(200, 200, 0);
        Assert.False(Assert.Single(classifier.Move(500, 200, 50)).IsFinal);
        var gesture = Assert.Single(classifier.Up(600, 200, 100));
        Assert.True(gesture.IsFinal);
        Assert.Equal(PlayerGestureKind.SeekDrag, gesture.Kind);
        Assert.Equal(TimeSpan.FromSeconds(45), gesture.SeekOffset);
    }

    [Theory]
    [InlineData(200, PlayerGestureKind.BrightnessDrag)]
    [InlineData(600, PlayerGestureKind.VolumeDrag)]
    public void Left_vertical_is_brightness_right_is_volume(int x, PlayerGestureKind kind)
    {
        classifier.Down(x, 300, 0);
        var gesture = Assert.Single(classifier.Move(x, 100, 50));
        Assert.Equal(kind, gesture.Kind);
        Assert.Equal(0.5, gesture.LevelDelta);
    }

    [Fact]
    public void Single_tap_waits_for_double_tap_window()
    {
        classifier.Down(400, 200, 0);
        Assert.Empty(classifier.Up(400, 200, 0));
        Assert.Empty(classifier.Tick(299));
        Assert.Equal(PlayerGestureKind.SingleTap, Assert.Single(classifier.Tick(301)).Kind);
    }

    [Theory]
    [InlineData(100, PlayerGestureKind.DoubleTapLeft)]
    [InlineData(200, PlayerGestureKind.DoubleTapCenter)]
    [InlineData(400, PlayerGestureKind.DoubleTapCenter)]
    [InlineData(600, PlayerGestureKind.DoubleTapCenter)]
    [InlineData(700, PlayerGestureKind.DoubleTapRight)]
    public void Double_tap_zones(int x, PlayerGestureKind kind)
    {
        classifier.Down(x, 200, 0);
        classifier.Up(x, 200, 5);
        classifier.Down(x, 200, 100);
        Assert.Equal(kind, Assert.Single(classifier.Up(x, 200, 120)).Kind);
        Assert.Empty(classifier.Tick(550));
    }

    [Fact]
    public void Hold_starts_and_ends()
    {
        classifier.Down(400, 200, 0);
        Assert.Equal(PlayerGestureKind.HoldStart, Assert.Single(classifier.Tick(500)).Kind);
        Assert.Empty(classifier.Move(450, 200, 550));
        Assert.Equal(PlayerGestureKind.HoldEnd, Assert.Single(classifier.Up(450, 200, 600)).Kind);
    }
}
