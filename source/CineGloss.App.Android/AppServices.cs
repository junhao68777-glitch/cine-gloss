using Build = Android.OS.Build;
using CineGloss.App.Android.Playback;
using CineGloss.App.Android.Secrets;
using CineGloss.App.Android.Threading;
using CineGloss.App.Android.Updates;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Queue;
using CineGloss.Infrastructure.Library;
using CineGloss.Infrastructure.MediaServers;
using CineGloss.Infrastructure.MediaServers.Http;
using CineGloss.Infrastructure.Storage;
using CineGloss.Infrastructure.Threading;
using CineGloss.Presentation.MediaServers;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Recent;
using CineGloss.Presentation.Settings;
using CineGloss.Presentation.Shell;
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
            .AddSingleton<IAppLog>(services =>
            {
                var log = new FileAppLog(paths.LogsDirectory, services.GetRequiredService<IClock>());
#if CINEGLOSS_SELFTEST
                return new SelfTest.LogcatMirrorAppLog(log);
#else
                return log;
#endif
            })
            .AddSingleton(services => new PlayerHost(global::Android.App.Application.Context,
                services.GetRequiredService<IUiDispatcher>(), services.GetRequiredService<ITimerFactory>(),
                services.GetRequiredService<IAppLog>()))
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
            .AddSingleton(services => new ServerImageCache(paths.PostersDirectory, paths.FramesDirectory, services.GetRequiredService<IMediaServerRepository>()))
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
            .AddSingleton(new LibraryImages(paths.PostersDirectory, paths.FramesDirectory, File.Exists))
            .AddSingleton<Func<string, VideoTranslationStatus>>(_ => path =>
                new VideoTranslationStatus(VideoTranslationState.NotTranslated, 0, 0, false))
            .AddSingleton(TimeZoneInfo.Local)
            .AddSingleton<IMediaAvailability>(services => new MediaAvailabilityService(
                services.GetRequiredService<IMediaServerRepository>(), services.GetRequiredService<MediaServerStates>(), File.Exists))
            .AddTransient<HomeViewModel>()
            .AddTransient(services =>
            {
                var images = services.GetRequiredService<LibraryImages>();
                var items = services.GetRequiredService<IMediaItemRepository>();
                return new RecentViewModel(
                    services.GetRequiredService<IWatchHistoryRepository>(), services.GetRequiredService<IMediaAvailability>(),
                    TimeZoneInfo.Local, frameImage: id => images.Frame(items.Find(id)?.FrameFile ?? $"{id}.jpg"),
                    states: services.GetRequiredService<MediaServerStates>(), clock: services.GetRequiredService<IClock>());
            })
            .AddSingleton<ScanIndicatorViewModel>()
            .AddSingleton<ServerNoticeViewModel>()
            .AddSingleton<Shell.SyncCoordinator>()
            .BuildServiceProvider();
    }

    public T Get<T>() where T : notnull => provider.GetRequiredService<T>();

    public PosterWallViewModel CreatePosterWall(MediaKind kind) => new(kind, Get<ILibraryRepository>(),
        Get<LibraryImages>(), Get<Func<string, VideoTranslationStatus>>(), Get<MediaServerStates>());

    public TitleDetailViewModel CreateDetail(long id) => new(id, Get<ILibraryRepository>(),
        Get<IWatchHistoryRepository>(), Get<LibraryImages>(), Get<Func<string, VideoTranslationStatus>>(),
        Get<IMediaAvailability>(), Get<MediaServerStates>(), File.Exists);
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
