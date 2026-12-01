namespace CineGloss.App.Windows.Pages;

/// <summary>
/// A page whose background image reaches the window's top edge (home, detail). The shell keeps the top bar clear
/// until the page scrolls past ~40px, then turns it to glass (UX-NAV-01).
/// </summary>
internal interface IBackdropPage
{
    double ScrollOffset { get; }
    event EventHandler<double>? ScrollOffsetChanged;
}
