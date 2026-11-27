using CineGloss.Core.Playback;
using CineGloss.Presentation.Settings;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Settings;

public sealed class SettingsViewModelTests
{
    [Fact]
    public void Audio_settings_are_saved()
    {
        var store = new MemorySettings();
        var vm = new SettingsViewModel(store, new TestAudioCatalog());
        Assert.Equal("系统默认", vm.AudioDevices[0].Description);
        vm.SelectedAudioDevice = vm.AudioDevices[1].Name;
        vm.AudioPassthrough = true;
        Assert.Equal("wasapi/test", store.Current.Playback.AudioDevice);
        Assert.True(store.Current.Playback.AudioPassthrough);
    }

    private sealed class TestAudioCatalog : IAudioDeviceCatalog
    {
        public IReadOnlyList<AudioDevice> List() => [new("auto", "Default"), new("wasapi/test", "HDMI")];
    }

    [Fact]
    public void Threshold_change_is_saved()
    {
        var store = new MemorySettings();
        var vm = new SettingsViewModel(store, new TestAudioCatalog());
        Assert.Equal([3, 5, 10], vm.WatchedThresholdOptions);
        Assert.Equal(3, vm.WatchedThresholdPercent);
        vm.WatchedThresholdPercent = 10;
        Assert.Equal(10, store.Current.Playback.WatchedThresholdPercent);
    }
}
