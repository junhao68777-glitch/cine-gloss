using CineGloss.App.Windows.Files;
using CineGloss.App.Windows.Input;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Infrastructure.Library;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Navigation;
using CineGloss.Presentation.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CineGloss.App.Windows;

public partial class App : Application
{
    private bool pickingFolder;
    private readonly CancellationTokenSource lifetimeCts = new();

    internal MainWindow MainWindow { get; private set; } = null!;
    internal AppServices Services { get; private set; } = null!;

    public App()
    {
        InitializeComponent();
        FocusVisualKind = FocusVisualKind.HighVisibility;
        FocusVisuals.Attach();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        Services = new AppServices(DispatcherQueue.GetForCurrentThread());
        Services.Provider.GetRequiredService<IAppLog>().Write("app.started", $"version={typeof(App).Assembly.GetName().Version}");
        _ = Services.Provider.GetRequiredService<LexiconHandle>();
        MainWindow = new MainWindow();
        var updates = Services.Provider.GetRequiredService<UpdateViewModel>();
        updates.RestartRequested += (_, _) => MainWindow.Close();
        MainWindow.Closed += (_, _) =>
        {
            lifetimeCts.Cancel();
            lifetimeCts.Dispose();
            Services.Dispose();
        };
        MainWindow.Navigator.ShowShell();
        MainWindow.Activate();
        _ = updates.CheckOnStartupAsync(lifetimeCts.Token);
        StartLibrary();
        var path = Environment.GetCommandLineArgs().Skip(1).FirstOrDefault(arg => !arg.StartsWith("--", StringComparison.Ordinal));
        if (path is not null)
            await OpenPathAsync(path, await MainWindow.GetXamlRootAsync());
    }

    private void StartLibrary()
    {
        var library = Services.Provider.GetRequiredService<LibraryService>();
#if DEBUG
        var devFolders = Environment.GetEnvironmentVariable("CINEGLOSS_DEV_LIBRARY");
        if (!string.IsNullOrWhiteSpace(devFolders))
        {
            var existing = new HashSet<string>(library.Roots.Select(r => r.Path), StringComparer.OrdinalIgnoreCase);
            foreach (var raw in devFolders.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(raw));
                if (Directory.Exists(full) && !existing.Contains(full))
                    library.AddFolder(full);
            }
        }
#endif
        library.Start();
        Services.Provider.GetRequiredService<MediaProbeWorker>().Start();
        Services.Provider.GetRequiredService<MetadataService>().Start();
    }

    internal async Task AddLibraryFolderAsync()
    {
        if (pickingFolder)
            return;
        pickingFolder = true;
        try
        {
            var picker = Services.Provider.GetRequiredService<LibraryFolderPicker>();
            var path = await picker.PickAsync(MainWindow.AppWindow.Id);
            if (!string.IsNullOrWhiteSpace(path))
                Services.Provider.GetRequiredService<ILibraryService>().AddFolder(path);
        }
        finally
        {
            pickingFolder = false;
        }
    }

    internal async Task OpenPathAsync(string path, XamlRoot root, Action? deleteHistory = null, bool openTranslationPanel = false, bool fromStart = false)
    {
        var launch = Services.Provider.GetRequiredService<PlaybackLauncher>().Prepare(path, fromStart);
        if (launch is LaunchResult.Ready ready)
        {
            var session = openTranslationPanel ? ready.Session with { OpenTranslationPanel = true } : ready.Session;
            MainWindow.Navigator.Play(session);
            return;
        }

        if (launch is LaunchResult.Unavailable unavailable)
        {
            var expired = unavailable.Availability.Kind == AvailabilityKind.ServerExpired;
            var name = unavailable.Availability.ServerName;
            var notice = new ContentDialog
            {
                XamlRoot = root,
                Title = expired ? "登录已失效" : "服务器离线",
                Content = expired ? $"服务器“{name}”的登录已失效" : $"服务器“{name}”现在连不上",
                CloseButtonText = "确定",
                CloseButtonStyle = (Style)Resources[expired ? "CgButtonStyle" : "CgPrimaryButtonStyle"],
                PrimaryButtonText = expired ? "去重新登录" : "",
                DefaultButton = expired ? ContentDialogButton.Primary : ContentDialogButton.Close
            };
            if (await notice.ShowAsync() == ContentDialogResult.Primary)
                OpenLibrarySettings();
            return;
        }

        var dialog = new ContentDialog
        {
            XamlRoot = root,
            RequestedTheme = (root.Content as FrameworkElement)?.ActualTheme ?? ElementTheme.Default,
            Title = "找不到源文件", CloseButtonText = "确定",
            CloseButtonStyle = (Style)Resources[deleteHistory is null ? "CgPrimaryButtonStyle" : "CgButtonStyle"],
            PrimaryButtonText = deleteHistory is null ? "" : "删除这条记录",
            PrimaryButtonStyle = (Style)Resources["CgDangerButtonStyle"],
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            deleteHistory?.Invoke();
    }

    internal void OpenLibrarySettings() => MainWindow.Navigator.Navigate(new PageRequest(PageKey.Settings) { OpenLibrarySettings = true }, true);
}
