using CineGloss.Presentation.Settings;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Settings;

public sealed class SettingsViewModelTests
{
    [Fact]
    public void Threshold_change_is_saved()
    {
        var store = new MemorySettings();
        var vm = new SettingsViewModel(store);
        Assert.Equal([3, 5, 10], vm.WatchedThresholdOptions);
        Assert.Equal(3, vm.WatchedThresholdPercent);
        vm.WatchedThresholdPercent = 10;
        Assert.Equal(10, store.Current.Playback.WatchedThresholdPercent);
    }
}
