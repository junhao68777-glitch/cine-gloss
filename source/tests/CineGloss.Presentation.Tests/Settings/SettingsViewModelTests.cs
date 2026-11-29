using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Presentation.Settings;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Settings;

public sealed class SettingsViewModelTests
{
    [Fact]
    public void Cursor_speed_options_and_save()
    {
        var store = new MemorySettings();
        var vm = new SettingsViewModel(store, new TestAudioCatalog());
        Assert.Equal(["慢", "中", "快"], vm.CursorSpeedOptions.Select(o => o.Label).ToArray());
        Assert.Equal(GamepadCursorSpeed.Medium, vm.CursorSpeed);
        vm.CursorSpeed = GamepadCursorSpeed.Fast;
        Assert.Equal(GamepadCursorSpeed.Fast, store.Current.Gamepad.CursorSpeed);
    }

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

    [Fact]
    public void Subtitle_options_update_settings()
    {
        var store = new MemorySettings();
        var vm = new SettingsViewModel(store, new TestAudioCatalog());

        Assert.Equal(["小", "中", "大", "特大"], vm.TextSizeOptions.Select(o => o.Label).ToArray());
        Assert.Equal(["标准", "较高", "更高"], vm.BottomOffsetOptions.Select(o => o.Label).ToArray());

        vm.OriginalSubtitleSize = SubtitleTextSize.ExtraLarge;
        vm.TranslationSubtitleSize = SubtitleTextSize.Small;
        vm.SubtitleBottomOffset = SubtitleBottomOffset.Highest;

        Assert.Equal(SubtitleTextSize.ExtraLarge, store.Current.Subtitle.OriginalSize);
        Assert.Equal(SubtitleTextSize.Small, store.Current.Subtitle.TranslationSize);
        Assert.Equal(SubtitleBottomOffset.Highest, store.Current.Subtitle.BottomOffset);
    }

    [Fact]
    public void Lookup_auto_pause_updates_settings()
    {
        var store = new MemorySettings();
        var vm = new SettingsViewModel(store, new TestAudioCatalog());

        Assert.True(vm.LookupAutoPause);
        vm.LookupAutoPause = false;
        Assert.False(store.Current.Lookup.AutoPause);
    }

    [Fact]
    public void Exam_mark_options_update_settings()
    {
        var store = new MemorySettings();
        var vm = new SettingsViewModel(store, new TestAudioCatalog());

        Assert.True(vm.MarkKaoyan);
        Assert.True(vm.MarkCet6);
        vm.MarkKaoyan = false;
        vm.MarkCet6 = false;
        Assert.False(store.Current.Lookup.MarkKaoyan);
        Assert.False(store.Current.Lookup.MarkCet6);
    }

    [Fact]
    public void Appearance_settings_are_saved()
    {
        var store = new MemorySettings();
        var vm = new SettingsViewModel(store, new TestAudioCatalog());

        Assert.Equal(["跟随系统", "浅色", "深色"], vm.ThemeOptions.Select(o => o.Label).ToArray());
        Assert.Equal(AppTheme.System, vm.Theme);
        Assert.False(vm.ReduceMotion);

        vm.Theme = AppTheme.Dark;
        vm.ReduceMotion = true;

        Assert.Equal(AppTheme.Dark, store.Current.Appearance.Theme);
        Assert.True(store.Current.Appearance.ReduceMotion);
    }
}
