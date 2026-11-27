using CineGloss.Infrastructure.Mpv;

namespace CineGloss.Infrastructure.Tests.Mpv;

public sealed class MpvAudioDeviceCatalogTests
{
    [Fact]
    public void First_device_is_auto()
    {
        var devices = new MpvAudioDeviceCatalog().List();
        Assert.Equal("auto", devices[0].Name);
        Assert.All(devices.Skip(1), device => Assert.StartsWith("wasapi/", device.Name));
    }
}
