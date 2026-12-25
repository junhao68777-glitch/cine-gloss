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

    [Fact]
    public void Back_from_detail_returns_the_state_the_wall_saved()
    {
        var stack = new NavigationStack();
        stack.Navigate(new PageRequest(PageKey.Movies), true);
        var state = new PageState { Position = new ScrollAnchor("7", 6, -20) };
        stack.SaveState(state);
        stack.Navigate(new PageRequest(PageKey.Detail, 7), false);

        Assert.Null(stack.CurrentState);
        Assert.True(stack.GoBack());
        Assert.Same(state, stack.CurrentState);
    }

    [Fact]
    public void Menu_navigation_starts_without_state()
    {
        var stack = new NavigationStack();
        stack.Navigate(new PageRequest(PageKey.Movies), true);
        stack.SaveState(new PageState { Position = new ScrollAnchor("7", 6, -20) });
        stack.Navigate(new PageRequest(PageKey.Movies), true);

        Assert.Null(stack.CurrentState);
    }

    [Fact]
    public void Two_levels_each_keep_their_own_state()
    {
        var stack = new NavigationStack();
        var home = new PageState { Season = 1 };
        var detail = new PageState { Season = 2 };
        stack.SaveState(home);
        stack.Navigate(new PageRequest(PageKey.Detail, 1), false);
        stack.SaveState(detail);
        stack.Navigate(new PageRequest(PageKey.Settings), false);

        Assert.True(stack.GoBack());
        Assert.Same(detail, stack.CurrentState);
        Assert.True(stack.GoBack());
        Assert.Same(home, stack.CurrentState);
    }
}
