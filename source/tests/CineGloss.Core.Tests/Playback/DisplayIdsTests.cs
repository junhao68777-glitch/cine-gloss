using CineGloss.Core.Playback;
using Xunit;

namespace CineGloss.Core.Tests.Playback;

public sealed class DisplayIdsTests
{
    [Theory]
    [InlineData((ushort)0xA320, (ushort)0x0089, "HEC0089")]
    [InlineData((ushort)0x2D4C, (ushort)0x4188, "SAM4188")]
    public void Edid_vendor_letters_and_product_code(ushort manufacturer, ushort product, string expected) =>
        Assert.Equal(expected, DisplayIds.FromEdid(manufacturer, product));
}
