using CineGloss.App.Windows.Pages;
using CineGloss.App.Windows.Themes;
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
        Motion.Navigate(root, typeof(ShellPage));
        ShowContent(stack.Current);
    }

    public Task OpenFileAsync() => Shell.OpenFileAsync();

    public void Navigate(PageRequest page, bool fromNavigationMenu)
    {
        stack.Navigate(page, fromNavigationMenu);
        ShowContent(page);
    }

    public void Navigate(PageKey page, bool fromNavigationMenu) =>
        Navigate(new PageRequest(page), fromNavigationMenu);

    public void Play(PlayerSession session)
    {
        if (stack.Current.Page == PageKey.Player || !Motion.Navigate(root, typeof(PlayerPage), session))
            return;
        stack.Navigate(new PageRequest(PageKey.Player), false);
        window.SetTitleBar(((PlayerPage)root.Content).TitleBarElement);
        window.RefreshTitleBarTheme();
    }

    public void GoBack()
    {
        var wasPlayer = stack.Current.Page == PageKey.Player;
        if (!stack.GoBack())
            return;
        if (wasPlayer)
            Motion.GoBack(root);
        ShowContent(stack.Current);
    }

    private void ShowContent(PageRequest page)
    {
        Shell.ShowContent(page);
        window.SetTitleBar(Shell.TitleBarElement);
        window.RefreshTitleBarTheme();
    }
}
