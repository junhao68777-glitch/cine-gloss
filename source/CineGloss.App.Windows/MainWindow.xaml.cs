using CineGloss.App.Windows.Pages;
using CineGloss.Presentation.Playback;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace CineGloss.App.Windows;

public sealed partial class MainWindow : Window
{
    private bool closing;

    public MainWindow()
    {
        InitializeComponent();
        AppWindow.Closing += OnClosing;
        Closed += OnClosed;
    }

    private async void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (RootFrame.Content is not PlayerPage player)
            return;

        args.Cancel = true;
        if (closing)
            return;

        closing = true;
        await player.CloseAsync();
        AppWindow.Closing -= OnClosing;
        Close();
    }

    private async void OnClosed(object sender, WindowEventArgs args)
    {
        if (RootFrame.Content is PlayerPage player)
            await player.CloseAsync();
    }

    internal void Navigate(PlayerSession? session)
    {
        if (session is null)
            RootFrame.Navigate(typeof(StartPage));
        else
            RootFrame.Navigate(typeof(PlayerPage), session);
    }
}
