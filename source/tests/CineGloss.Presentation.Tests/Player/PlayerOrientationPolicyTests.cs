using CineGloss.Presentation.Player.Touch;

namespace CineGloss.Presentation.Tests.Player;

public sealed class PlayerOrientationPolicyTests
{
    [Theory]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    public void Back_leaves_full_screen_only_on_a_landscape_phone(bool isTablet, bool landscape, bool expected) =>
        Assert.Equal(expected, new PlayerOrientationPolicy(isTablet).BackLeavesFullScreen(landscape));

    [Fact]
    public void Forced_orientation_holds_until_device_matches()
    {
        var policy = new PlayerOrientationPolicy(isTablet: false);
        policy.Force(landscape: false);

        Assert.False(policy.OnDeviceHeld(landscape: true, autoRotate: true));
        Assert.Equal(false, policy.ForcedLandscape);
        Assert.True(policy.OnDeviceHeld(landscape: false, autoRotate: true));
        Assert.Null(policy.ForcedLandscape);
    }

    [Fact]
    public void Rotation_lock_keeps_forced_landscape()
    {
        var policy = new PlayerOrientationPolicy(isTablet: false);
        policy.Force(landscape: true);

        Assert.False(policy.OnDeviceHeld(landscape: true, autoRotate: false));
        Assert.Equal(true, policy.ForcedLandscape);
    }
}
