using CineGloss.App.Windows.Pages;
using CineGloss.App.Windows.Navigation;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace CineGloss.App.Windows;

public sealed partial class MainWindow : Window
{
    private bool closing;
    internal PageNavigator Navigator { get; }

    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        Navigator = new PageNavigator(this, RootFrame);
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

    internal Task<XamlRoot> GetXamlRootAsync()
    {
        if (RootFrame.IsLoaded)
            return Task.FromResult(RootFrame.XamlRoot);

        var ready = new TaskCompletionSource<XamlRoot>(TaskCreationOptions.RunContinuationsAsynchronously);
        RootFrame.Loaded += OnLoaded;
        return ready.Task;

        void OnLoaded(object sender, RoutedEventArgs args)
        {
            RootFrame.Loaded -= OnLoaded;
            ready.SetResult(RootFrame.XamlRoot);
        }
    }
}
