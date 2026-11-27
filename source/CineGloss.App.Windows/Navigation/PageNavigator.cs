using CineGloss.App.Windows.Pages;
using CineGloss.Presentation.Navigation;
using CineGloss.Presentation.Playback;
using Microsoft.UI.Xaml.Controls;

namespace CineGloss.App.Windows.Navigation;

internal sealed class PageNavigator(MainWindow window, Frame root)
{
    private readonly NavigationStack stack = new();
    private ShellPage Shell => (ShellPage)root.Content;

    public void ShowShell()
    {
        root.Navigate(typeof(ShellPage));
        ShowContent(stack.Current);
    }

    public Task OpenFileAsync() => Shell.OpenFileAsync();

    public void Navigate(PageKey page, bool fromNavigationMenu)
    {
        stack.Navigate(page, fromNavigationMenu);
        ShowContent(page);
    }

    public void Play(PlayerSession session)
    {
        if (stack.Current == PageKey.Player || !root.Navigate(typeof(PlayerPage), session))
            return;
        stack.Navigate(PageKey.Player, false);
        window.SetTitleBar(((PlayerPage)root.Content).TitleBarElement);
    }

    public void GoBack()
    {
        var wasPlayer = stack.Current == PageKey.Player;
        if (!stack.GoBack())
            return;
        if (wasPlayer)
            root.GoBack();
        ShowContent(stack.Current);
    }

    private void ShowContent(PageKey page)
    {
        Shell.ShowContent(page);
        window.SetTitleBar(Shell.TitleBarElement);
    }
}
