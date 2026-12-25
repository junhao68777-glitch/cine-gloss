using CineGloss.Presentation.Navigation;
using CineGloss.Presentation.Shell;

namespace CineGloss.Presentation.Tests.Shell;

public sealed class BrowseBannerTests
{
    [Theory]
    [InlineData(PageKey.Home, true, true, BannerKind.Expired)]
    [InlineData(PageKey.Movies, false, true, BannerKind.Update)]
    [InlineData(PageKey.Recent, false, true, BannerKind.Update)]
    [InlineData(PageKey.Detail, false, true, BannerKind.None)]
    [InlineData(PageKey.Detail, true, false, BannerKind.Expired)]
    [InlineData(PageKey.Settings, true, true, BannerKind.None)]
    public void Chooses_one_banner(PageKey page, bool expired, bool update, BannerKind expected) =>
        Assert.Equal(expected, BrowseBanner.Choose(page, expired, update));
}
