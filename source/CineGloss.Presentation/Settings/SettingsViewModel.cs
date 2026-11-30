using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;

namespace CineGloss.Presentation.Settings;

public sealed record SettingOption<T>(T Value, string Label);

public sealed class SettingsViewModel(ISettingsStore settings, IAudioDeviceCatalog audioDevices)
{
    public IReadOnlyList<SettingOption<AppTheme>> ThemeOptions { get; } = Array.AsReadOnly(new SettingOption<AppTheme>[]
    {
        new(AppTheme.System, "跟随系统"),
        new(AppTheme.Light, "浅色"),
        new(AppTheme.Dark, "深色"),
    });

    public AppTheme Theme
    {
        get => settings.Current.Appearance.Theme;
        set
        {
            if (value != Theme && Enum.IsDefined(value))
                settings.Update(s => s with { Appearance = s.Appearance with { Theme = value } });
        }
    }

    public bool ReduceMotion
    {
        get => settings.Current.Appearance.ReduceMotion;
        set
        {
            if (value != ReduceMotion)
                settings.Update(s => s with { Appearance = s.Appearance with { ReduceMotion = value } });
        }
    }

    public IReadOnlyList<int> WatchedThresholdOptions { get; } = Array.AsReadOnly(new[] { 3, 5, 10 });
    public IReadOnlyList<AudioDevice> AudioDevices { get; } = audioDevices.List()
        .Select(device => device.Name == "auto" ? device with { Description = "系统默认" } : device).ToArray();

    public IReadOnlyList<SettingOption<SubtitleTextSize>> TextSizeOptions { get; } = Array.AsReadOnly(new SettingOption<SubtitleTextSize>[]
    {
        new(SubtitleTextSize.Small, "小"),
        new(SubtitleTextSize.Medium, "中"),
        new(SubtitleTextSize.Large, "大"),
        new(SubtitleTextSize.ExtraLarge, "特大"),
    });

    public IReadOnlyList<SettingOption<SubtitleBottomOffset>> BottomOffsetOptions { get; } = Array.AsReadOnly(new SettingOption<SubtitleBottomOffset>[]
    {
        new(SubtitleBottomOffset.Standard, "标准"),
        new(SubtitleBottomOffset.Higher, "较高"),
        new(SubtitleBottomOffset.Highest, "更高"),
    });

    public IReadOnlyList<SettingOption<OriginalModeTranslation>> OriginalModeTranslationOptions { get; } = Array.AsReadOnly(new SettingOption<OriginalModeTranslation>[]
    {
        new(OriginalModeTranslation.Blur, "模糊遮挡"),
        new(OriginalModeTranslation.OnDemand, "按需显示"),
    });

    public IReadOnlyList<SettingOption<CueStripPlacement>> CueStripPlacementOptions { get; } = Array.AsReadOnly(new SettingOption<CueStripPlacement>[]
    {
        new(CueStripPlacement.WithControls, "跟随控制栏"),
        new(CueStripPlacement.Always, "常驻"),
    });

    public IReadOnlyList<SettingOption<GamepadCursorSpeed>> CursorSpeedOptions { get; } = Array.AsReadOnly(new SettingOption<GamepadCursorSpeed>[]
    {
        new(GamepadCursorSpeed.Slow, "慢"),
        new(GamepadCursorSpeed.Medium, "中"),
        new(GamepadCursorSpeed.Fast, "快"),
    });

    public GamepadCursorSpeed CursorSpeed
    {
        get => settings.Current.Gamepad.CursorSpeed;
        set
        {
            if (value != CursorSpeed && Enum.IsDefined(value))
                settings.Update(s => s with { Gamepad = s.Gamepad with { CursorSpeed = value } });
        }
    }

    public string SelectedAudioDevice
    {
        get => AudioDevices.Any(device => device.Name == settings.Current.Playback.AudioDevice)
            ? settings.Current.Playback.AudioDevice : "auto";
        set
        {
            if (value != settings.Current.Playback.AudioDevice && AudioDevices.Any(device => device.Name == value))
                UpdatePlayback(playback => playback with { AudioDevice = value });
        }
    }

    public bool AudioPassthrough
    {
        get => settings.Current.Playback.AudioPassthrough;
        set
        {
            if (value != AudioPassthrough)
                UpdatePlayback(playback => playback with { AudioPassthrough = value });
        }
    }

    public int WatchedThresholdPercent
    {
        get => settings.Current.Playback.WatchedThresholdPercent;
        set
        {
            if (value != WatchedThresholdPercent && WatchedThresholdOptions.Contains(value))
                UpdatePlayback(playback => playback with { WatchedThresholdPercent = value });
        }
    }

    public SubtitleTextSize OriginalSubtitleSize
    {
        get => settings.Current.Subtitle.OriginalSize;
        set
        {
            if (value != OriginalSubtitleSize && Enum.IsDefined(value))
                UpdateSubtitle(subtitle => subtitle with { OriginalSize = value });
        }
    }

    public SubtitleTextSize TranslationSubtitleSize
    {
        get => settings.Current.Subtitle.TranslationSize;
        set
        {
            if (value != TranslationSubtitleSize && Enum.IsDefined(value))
                UpdateSubtitle(subtitle => subtitle with { TranslationSize = value });
        }
    }

    public SubtitleBottomOffset SubtitleBottomOffset
    {
        get => settings.Current.Subtitle.BottomOffset;
        set
        {
            if (value != SubtitleBottomOffset && Enum.IsDefined(value))
                UpdateSubtitle(subtitle => subtitle with { BottomOffset = value });
        }
    }

    public bool ShowTranslationOnManualPause
    {
        get => settings.Current.Subtitle.ShowTranslationOnManualPause;
        set
        {
            if (value != ShowTranslationOnManualPause)
                UpdateSubtitle(subtitle => subtitle with { ShowTranslationOnManualPause = value });
        }
    }

    public OriginalModeTranslation OriginalModeTranslation
    {
        get => settings.Current.Subtitle.OriginalModeTranslation;
        set
        {
            if (value != OriginalModeTranslation && Enum.IsDefined(value))
                UpdateSubtitle(subtitle => subtitle with { OriginalModeTranslation = value });
        }
    }

    public bool ShowCueStrip
    {
        get => settings.Current.Subtitle.ShowCueStrip;
        set
        {
            if (value != ShowCueStrip)
                UpdateSubtitle(subtitle => subtitle with { ShowCueStrip = value });
        }
    }

    public CueStripPlacement CueStripPlacement
    {
        get => settings.Current.Subtitle.CueStripPlacement;
        set
        {
            if (value != CueStripPlacement && Enum.IsDefined(value))
                UpdateSubtitle(subtitle => subtitle with { CueStripPlacement = value });
        }
    }

    public bool MarkKaoyan
    {
        get => settings.Current.Lookup.MarkKaoyan;
        set
        {
            if (value != MarkKaoyan)
                UpdateLookup(lookup => lookup with { MarkKaoyan = value });
        }
    }

    public bool MarkCet6
    {
        get => settings.Current.Lookup.MarkCet6;
        set
        {
            if (value != MarkCet6)
                UpdateLookup(lookup => lookup with { MarkCet6 = value });
        }
    }

    public bool LookupAutoPause
    {
        get => settings.Current.Lookup.AutoPause;
        set
        {
            if (value != LookupAutoPause)
                UpdateLookup(lookup => lookup with { AutoPause = value });
        }
    }

    private void UpdatePlayback(Func<PlaybackSettings, PlaybackSettings> change) =>
        settings.Update(current => current with { Playback = change(current.Playback) });

    private void UpdateSubtitle(Func<SubtitleSettings, SubtitleSettings> change) =>
        settings.Update(current => current with { Subtitle = change(current.Subtitle) });

    private void UpdateLookup(Func<LookupSettings, LookupSettings> change) =>
        settings.Update(current => current with { Lookup = change(current.Lookup) });
}
