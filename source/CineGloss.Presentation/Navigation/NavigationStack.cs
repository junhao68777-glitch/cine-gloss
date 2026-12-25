namespace CineGloss.Presentation.Navigation;

public sealed class NavigationStack
{
    private readonly Stack<(PageRequest Page, PageState? State)> history = new();
    public PageRequest Current { get; private set; } = new(PageKey.Home);
    /// <summary>State saved for the current page; null when it was opened anew.</summary>
    public PageState? CurrentState { get; private set; }
    public bool CanGoBack => history.Count != 0;

    public void Navigate(PageRequest page, bool fromNavigationMenu)
    {
        if (fromNavigationMenu)
        {
            history.Clear();
            CurrentState = null;
        }
        else if (page != Current)
        {
            history.Push((Current, CurrentState));
            CurrentState = null;
        }
        Current = page;
    }

    public void SaveState(PageState state) => CurrentState = state;

    public bool GoBack()
    {
        if (!history.TryPop(out var entry))
            return false;
        (Current, CurrentState) = entry;
        return true;
    }
}
