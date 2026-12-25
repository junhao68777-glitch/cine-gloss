using CineGloss.Presentation.Navigation;

namespace CineGloss.Presentation.Shell;

public enum BannerKind { None, Expired, Update }

public static class BrowseBanner
{
    /// <summary>An expired sign-in wins; the update notice only appears on the three browse pages.</summary>
    public static BannerKind Choose(PageKey page, bool expired, bool update) => page switch
    {
        PageKey.Home or PageKey.Movies or PageKey.Tv or PageKey.Recent =>
            expired ? BannerKind.Expired : update ? BannerKind.Update : BannerKind.None,
        PageKey.Detail when expired => BannerKind.Expired,
        _ => BannerKind.None
    };
}
