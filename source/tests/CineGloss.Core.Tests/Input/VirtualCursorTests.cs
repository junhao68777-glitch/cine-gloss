using CineGloss.Core.Abstractions;
using CineGloss.Core.Input;

namespace CineGloss.Core.Tests.Input;

public sealed class VirtualCursorTests
{
    private static (double X, double Y) Move(double sx, double sy, int ms) =>
        VirtualCursor.Move(100, 100, sx, sy, 1000, TimeSpan.FromMilliseconds(ms), 800, 600);

    [Fact] public void Inside_dead_zone_does_not_move() => Assert.Equal((100.0, 100.0), Move(.19, 0, 16));
    [Fact] public void Full_right_moves_speed_times_dt() => Assert.Equal((116.0, 100.0), Move(1, 0, 16));
    [Fact] public void Stick_up_moves_up_on_screen() => Assert.Equal((100.0, 84.0), Move(0, 1, 16));
    [Fact] public void Curve_uses_exponent_1_7() => Assert.Equal(100 + Math.Pow(.5, 1.7) * 50, Move(.6, 0, 50).X, 6);
    [Fact] public void Elapsed_is_capped_at_50ms() => Assert.Equal(150, Move(1, 0, 200).X, 6);
    [Fact] public void Result_is_clamped_to_area() => Assert.Equal((800.0, 0.0),
        VirtualCursor.Move(790, 5, 1, 1, 100000, TimeSpan.FromMilliseconds(50), 800, 600));

    [Theory, InlineData(GamepadCursorSpeed.Slow, 600), InlineData(GamepadCursorSpeed.Medium, 1000), InlineData(GamepadCursorSpeed.Fast, 1600)]
    public void Speed_values(GamepadCursorSpeed speed, double pps) => Assert.Equal(pps, VirtualCursor.PixelsPerSecond(speed));
}
