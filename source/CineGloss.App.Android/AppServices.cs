using Build = Android.OS.Build;
using CineGloss.App.Android.Secrets;
using CineGloss.App.Android.Threading;
using CineGloss.App.Android.Updates;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Library;
using CineGloss.Infrastructure.MediaServers;
using CineGloss.Infrastructure.MediaServers.Http;
using CineGloss.Infrastructure.Storage;
using CineGloss.Infrastructure.Threading;
using CineGloss.Presentation.MediaServers;
using CineGloss.Presentation.Settings;
using CineGloss.Presentation.Threading;
using Microsoft.Extensions.DependencyInjection;

namespace CineGloss.App.Android;

internal sealed class AppServices : IDisposable
{
    private readonly ServiceProvider provider;

    public AppServices(string dataRoot)
    {
        var paths = new AppDataPaths(dataRoot);
        paths.EnsureCreated();

        provider = new ServiceCollection()
            .AddSingleton(paths)
            .AddSingleton<IUiDispatcher, MainThreadUiDispatcher>()
            .AddSingleton<ITimerFactory, MainThreadTimerFactory>()
            .AddSingleton<IClock, SystemClock>()
            .AddSingleton<IDelay, TaskDelay>()
            .AddSingleton<IAppLog>(services => new FileAppLog(paths.LogsDirectory, services.GetRequiredService<IClock>()))
            .AddSingleton<ISettingsStore>(_ => new JsonSettingsStore(paths.SettingsFile))
            .AddSingleton(_ => new SqliteDatabase(paths.DatabaseFile))
            .AddSingleton<ISecretStore>(services =>
                new AndroidKeystoreSecretStore(Path.Combine(dataRoot, "secrets.json"), services.GetRequiredService<IAppLog>()))
            .AddSingleton<IAppUpdater, NoAppUpdater>()
            .AddSingleton(services => new AboutViewModel(AppVersion.Informational, services.GetRequiredService<IAppUpdater>()))
            .AddSingleton<MediaServerHttp>()
            .AddSingleton(services => CreateClientOptions(services.GetRequiredService<ISettingsStore>()))
            .AddSingleton<JellyfinClient>()
            .AddSingleton<EmbyClient>()
            .AddSingleton<IMediaServerClients, MediaServerClients>()
            .AddSingleton<IServerProbe, ServerTypeProbe>()
            .AddSingleton<IMediaItemRepository, SqliteMediaItemRepository>()
            .AddSingleton<ILibraryRepository, SqliteLibraryRepository>()
            .AddSingleton<IMediaServerRepository, SqliteMediaServerRepository>()
            .AddSingleton<IWatchHistoryRepository, SqliteWatchHistoryRepository>()
            .AddSingleton(services =>
            {
                var states = new MediaServerStates();
                states.Load(services.GetRequiredService<IMediaServerRepository>().List().Select(server =>
                    new ServerStatus(server.Id, server.ServerId, server.Name, server.Kind, server.State)));
                return states;
            })
            .AddSingleton(services => new ServerImageCache(paths.PostersDirectory, services.GetRequiredService<IMediaServerRepository>()))
            .AddSingleton<ServerPlaybackReporter>()
            .AddSingleton<IPendingProgressReplayer>(services => services.GetRequiredService<ServerPlaybackReporter>())
            .AddSingleton<IPlaybackReporter>(services => services.GetRequiredService<ServerPlaybackReporter>())
            .AddSingleton<IServerSyncRunner, MediaServerSyncService>()
            .AddSingleton<LibraryChanges>()
            .AddSingleton<IMediaIdentifier>(_ => new MediaIdentifierChain([new FileNameMediaIdentifier()]))
            .AddSingleton<LibraryScanner>()
            .AddSingleton<ILibraryService>(services => new LibraryService(
                services.GetRequiredService<ILibraryRepository>(),
                services.GetRequiredService<LibraryScanner>(),
                services.GetRequiredService<LibraryChanges>(),
                services.GetRequiredService<IDelay>(),
                services.GetRequiredService<IAppLog>(),
                _ => new NoLibraryWatcher(),
                services.GetRequiredService<IServerSyncRunner>(),
                services.GetRequiredService<IMediaServerRepository>()))
            .AddSingleton<MediaServerListViewModel>()
            .AddSingleton(new ConnectServerTexts("页面顶部的“同步中”标记会显示进度", "这台设备"))
            .AddTransient<ConnectServerViewModel>()
            .BuildServiceProvider();
    }

    public T Get<T>() where T : notnull => provider.GetRequiredService<T>();
    public void Dispose() => provider.Dispose();

    private static MediaBrowserClientOptions CreateClientOptions(ISettingsStore settings)
    {
        var deviceId = new Lazy<string>(() =>
        {
            if (settings.Current.MediaServer.DeviceId is { Length: > 0 } existing)
                return existing;
            var created = Guid.NewGuid().ToString("N");
            settings.Update(current => current with
            {
                MediaServer = current.MediaServer with { DeviceId = created }
            });
            return created;
        });
        return new MediaBrowserClientOptions(Build.Model ?? "Android", AppVersion.Informational, () => deviceId.Value);
    }

    private sealed class NoLibraryWatcher : ILibraryWatcher
    {
        public event EventHandler? Changed { add { } remove { } }
        public event EventHandler? Overflowed { add { } remove { } }
        public void Dispose() { }
    }
}
