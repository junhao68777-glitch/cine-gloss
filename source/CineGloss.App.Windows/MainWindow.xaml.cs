using CineGloss.App.Windows.Input;
using CineGloss.App.Windows.Pages;
using CineGloss.App.Windows.Navigation;
using CineGloss.App.Windows.Themes;
using CineGloss.Core.Abstractions;
using CineGloss.Presentation.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace CineGloss.App.Windows;

public sealed partial class MainWindow : Window
{
    private bool closing;
    private readonly ThemeController themeController;
    internal Frame ContentRoot => RootFrame;
    internal PageNavigator Navigator { get; }
    internal GamepadInput Gamepad { get; }
    internal void RefreshTitleBarTheme() => themeController.UpdateTitleBarButtons();

    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico"));
        var services = ((App)Application.Current).Services.Provider;
        themeController = new ThemeController(
            this,
            services.GetRequiredService<ISettingsStore>(),
            services.GetRequiredService<IUiDispatcher>());
        themeController.Apply();
        Navigator = new PageNavigator(this, RootFrame);
        var emulation = Environment.GetEnvironmentVariable("CINEGLOSS_GAMEPAD_EMULATION") == "1";
        Gamepad = new GamepadInput(this, DispatcherQueue, () => RootFrame.Content as IGamepadHandler, emulation);
        FocusDriver.IsGamepadInput = () => Gamepad.LastInputWasGamepad;
        RootFrame.Navigated += OnRootNavigated;
        AppWindow.Closing += OnClosing;
        Closed += OnClosed;
    }

    private void OnRootNavigated(object sender, NavigationEventArgs args) => Gamepad.ReleaseCurrent();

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
        RootFrame.Navigated -= OnRootNavigated;
        themeController.Dispose();
        Gamepad.Dispose();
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
