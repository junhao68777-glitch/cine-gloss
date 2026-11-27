using CineGloss.Core.Abstractions;

namespace CineGloss.Presentation.Settings;

public sealed class SettingsViewModel(ISettingsStore settings)
{
    public IReadOnlyList<int> WatchedThresholdOptions { get; } = Array.AsReadOnly(new[] { 3, 5, 10 });

    public int WatchedThresholdPercent
    {
        get => settings.Current.Playback.WatchedThresholdPercent;
        set
        {
            if (value != WatchedThresholdPercent && WatchedThresholdOptions.Contains(value))
                settings.Update(current => current with { Playback = current.Playback with { WatchedThresholdPercent = value } });
        }
    }
}
