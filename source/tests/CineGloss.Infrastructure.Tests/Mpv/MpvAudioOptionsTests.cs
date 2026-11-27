using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Mpv;

namespace CineGloss.Infrastructure.Tests.Mpv;

public sealed class MpvAudioOptionsTests
{
    private const string Device = "wasapi/test";
    private static readonly AudioDevice[] Available = [new("auto", "Default"), new(Device, "HDMI")];

    [Fact]
    public void Default_is_follow_system_without_passthrough()
    {
        var options = MpvAudioOptions.Create(new(), Available).ToDictionary();
        Assert.Equal("auto", options["audio-device"]);
        Assert.Empty(options["audio-spdif"]);
        Assert.Equal("no", options["audio-exclusive"]);
        Assert.Equal("auto-safe", options["audio-channels"]);
    }

    [Fact]
    public void Passthrough_sets_spdif_codecs_and_keeps_device()
    {
        var options = MpvAudioOptions.Create(new PlaybackSettings { AudioDevice = Device, AudioPassthrough = true }, Available).ToDictionary();
        Assert.Equal(Device, options["audio-device"]);
        Assert.Equal("ac3,eac3,dts,dts-hd,truehd", options["audio-spdif"]);
        Assert.Equal("no", options["audio-exclusive"]);
    }

    [Fact]
    public void Missing_device_falls_back_to_auto() =>
        Assert.Equal("auto", MpvAudioOptions.Create(new PlaybackSettings { AudioDevice = "wasapi/missing" }, Available).ToDictionary()["audio-device"]);
}
