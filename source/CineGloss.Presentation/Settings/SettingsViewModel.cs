using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;

namespace CineGloss.Presentation.Settings;

public sealed class SettingsViewModel(ISettingsStore settings, IAudioDeviceCatalog audioDevices)
{
    public IReadOnlyList<int> WatchedThresholdOptions { get; } = Array.AsReadOnly(new[] { 3, 5, 10 });
    public IReadOnlyList<AudioDevice> AudioDevices { get; } = audioDevices.List()
        .Select(device => device.Name == "auto" ? device with { Description = "系统默认" } : device).ToArray();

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

    private void UpdatePlayback(Func<PlaybackSettings, PlaybackSettings> change) =>
        settings.Update(current => current with { Playback = change(current.Playback) });
}
