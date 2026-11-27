using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;

namespace CineGloss.Infrastructure.Mpv;

public static class MpvAudioOptions
{
    public const string PassthroughCodecs = "ac3,eac3,dts,dts-hd,truehd";

    public static IReadOnlyList<KeyValuePair<string, string>> Create(PlaybackSettings settings, IReadOnlyList<AudioDevice> available) =>
    [
        new("ao", "wasapi"),
        new("audio-device", available.Any(device => device.Name == settings.AudioDevice) ? settings.AudioDevice : "auto"),
        new("audio-spdif", settings.AudioPassthrough ? PassthroughCodecs : ""),
        new("audio-exclusive", "no"),
        new("audio-channels", "auto-safe"),
    ];
}
