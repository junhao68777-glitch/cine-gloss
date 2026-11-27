using Microsoft.UI.Dispatching;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Presentation.Playback;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;

namespace CineGloss.App.Windows;

public partial class App : Application
{
    internal MainWindow MainWindow { get; private set; } = null!;
    internal AppServices Services { get; private set; } = null!;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Services = new AppServices(DispatcherQueue.GetForCurrentThread());
        var provider = Services.Provider;
        provider.GetRequiredService<IAppLog>().Write("app.started", $"version={typeof(App).Assembly.GetName().Version}");
        MainWindow = new MainWindow();
        MainWindow.Closed += (_, _) => Services.Dispose();
        MainWindow.Activate();
        MainWindow.Navigate(GetCommandLineSession(provider));
    }

    private static PlayerSession? GetCommandLineSession(IServiceProvider provider)
    {
        var path = Environment.GetCommandLineArgs().Skip(1).FirstOrDefault(arg => !arg.StartsWith("--", StringComparison.Ordinal));
        if (path is null || provider.GetRequiredService<IVideoSourceFactory>().TryCreate(path) is not { } source)
            return null;

        var item = provider.GetRequiredService<IMediaItemRepository>().GetOrAdd(source.Identity);
        return new PlayerSession(item.Id, item.Title, source, null);
    }
}
