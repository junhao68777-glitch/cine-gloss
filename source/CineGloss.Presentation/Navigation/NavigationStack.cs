namespace CineGloss.Presentation.Navigation;

public sealed class NavigationStack
{
    private readonly Stack<PageKey> history = new();
    public PageKey Current { get; private set; } = PageKey.Home;
    public bool CanGoBack => history.Count != 0;

    public void Navigate(PageKey page, bool fromNavigationMenu)
    {
        if (fromNavigationMenu)
            history.Clear();
        else if (page != Current)
            history.Push(Current);
        Current = page;
    }

    public bool GoBack()
    {
        if (!history.TryPop(out var page))
            return false;
        Current = page;
        return true;
    }
}
