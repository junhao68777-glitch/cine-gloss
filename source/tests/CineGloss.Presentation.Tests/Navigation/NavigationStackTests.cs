using CineGloss.Presentation.Navigation;

namespace CineGloss.Presentation.Tests.Navigation;

public sealed class NavigationStackTests
{
    [Fact]
    public void Back_returns_to_page_before_player_then_home()
    {
        var stack = new NavigationStack();
        stack.Navigate(PageKey.Recent, false);
        stack.Navigate(PageKey.Player, false);
        Assert.True(stack.GoBack());
        Assert.Equal(PageKey.Recent, stack.Current);
        Assert.True(stack.GoBack());
        Assert.Equal(PageKey.Home, stack.Current);
        Assert.False(stack.GoBack());
    }

    [Fact]
    public void Menu_navigation_clears_stack()
    {
        var stack = new NavigationStack();
        stack.Navigate(PageKey.Recent, false);
        stack.Navigate(PageKey.Settings, true);
        Assert.Equal(PageKey.Settings, stack.Current);
        Assert.False(stack.CanGoBack);
    }
}
