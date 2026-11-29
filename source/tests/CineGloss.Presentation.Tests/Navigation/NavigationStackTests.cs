using CineGloss.Presentation.Navigation;

namespace CineGloss.Presentation.Tests.Navigation;

public sealed class NavigationStackTests
{
    [Fact]
    public void Back_returns_to_page_before_player_then_home()
    {
        var stack = new NavigationStack();
        stack.Navigate(new PageRequest(PageKey.Recent), false);
        stack.Navigate(new PageRequest(PageKey.Player), false);
        Assert.True(stack.GoBack());
        Assert.Equal(new PageRequest(PageKey.Recent), stack.Current);
        Assert.True(stack.GoBack());
        Assert.Equal(new PageRequest(PageKey.Home), stack.Current);
        Assert.False(stack.GoBack());
    }

    [Fact]
    public void Menu_navigation_clears_stack()
    {
        var stack = new NavigationStack();
        stack.Navigate(new PageRequest(PageKey.Recent), false);
        stack.Navigate(new PageRequest(PageKey.Settings), true);
        Assert.Equal(new PageRequest(PageKey.Settings), stack.Current);
        Assert.False(stack.CanGoBack);
    }

    [Fact]
    public void Detail_requests_keep_title_id_on_back()
    {
        var stack = new NavigationStack();
        stack.Navigate(new PageRequest(PageKey.Tv), true);
        stack.Navigate(new PageRequest(PageKey.Detail, 42), false);
        stack.Navigate(new PageRequest(PageKey.Player), false);

        Assert.True(stack.GoBack());
        Assert.Equal(new PageRequest(PageKey.Detail, 42), stack.Current);
        Assert.True(stack.GoBack());
        Assert.Equal(new PageRequest(PageKey.Tv), stack.Current);
    }
}
