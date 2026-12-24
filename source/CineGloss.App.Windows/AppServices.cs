using System.Net;
using System.Diagnostics;
using CineGloss.App.Windows.Files;
using CineGloss.App.Windows.Network;
using CineGloss.App.Windows.Security;
using CineGloss.App.Windows.Updates;
using CineGloss.App.Windows.Video;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.MediaServers;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Recent;
using CineGloss.Presentation.Settings;
using CineGloss.Presentation.Shell;
using CineGloss.Presentation.Text;
using CineGloss.App.Windows.Threading;
using CineGloss.Presentation.Threading;
using Microsoft.UI.Dispatching;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Lexicon;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;
using CineGloss.Core.SeriesContext;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Core.Translation.Tracing;
using CineGloss.Infrastructure.Lexicon;
using CineGloss.Infrastructure.Library;
using CineGloss.Infrastructure.MediaServers;
using CineGloss.Infrastructure.MediaServers.Http;
using CineGloss.Infrastructure.Metadata;
using CineGloss.Infrastructure.Playback;
using CineGloss.Infrastructure.Mpv;
using CineGloss.Infrastructure.Storage;
using CineGloss.Infrastructure.Subtitles;
using CineGloss.Infrastructure.Threading;
using CineGloss.Infrastructure.Translation;
using Microsoft.Extensions.DependencyInjection;

namespace CineGloss.App.Windows;

internal sealed class AppServices : IDisposable
{
    private readonly ServiceProvider provider;

    public AppServices(DispatcherQueue dispatcher)
    {
        var paths = AppDataPaths.ResolveForCurrentUser(VelopackInstallRoot.Get(), out var migration);
        paths.EnsureCreated();
        provider = new ServiceCollection()
            .AddSingleton(paths)
            .AddSingleton<IUiDispatcher>(new DispatcherQueueUiDispatcher(dispatcher))
            .AddSingleton<ITimerFactory>(new DispatcherQueueTimerFactory(dispatcher))
            .AddSingleton<IClock, SystemClock>()
            .AddSingleton<IDelay, TaskDelay>()
            .AddSingleton<IAppLog>(services => new FileAppLog(paths.LogsDirectory, services.GetRequiredService<IClock>()))
            .AddSingleton<ISettingsStore>(_ => new JsonSettingsStore(paths.SettingsFile))
            .AddSingleton<ISecretStore>(_ => new CredentialSecretStore(Environment.GetEnvironmentVariable("CINEGLOSS_CREDENTIAL_SCOPE")))
            .AddSingleton(_ => new MediaServerHttp())
            .AddSingleton(services =>
            {
                var settings = services.GetRequiredService<ISettingsStore>();
                var deviceId = new Lazy<string>(() =>
                {
                    if (settings.Current.MediaServer.DeviceId is { Length: > 0 } existing)
                        return existing;
                    settings.Update(current => current with
                    {
                        MediaServer = current.MediaServer with { DeviceId = Guid.NewGuid().ToString("N") }
                    });
                    return settings.Current.MediaServer.DeviceId!;
                });
                return new MediaBrowserClientOptions(Environment.MachineName, AppVersion.Informational, () => deviceId.Value);
            })
            .AddSingleton<JellyfinClient>()
            .AddSingleton<EmbyClient>()
            .AddSingleton<IMediaServerClients, MediaServerClients>()
            .AddSingleton<IServerProbe, ServerTypeProbe>()
            .AddTransient<ConnectServerViewModel>()
            .AddTransient<MediaServerListViewModel>()
            .AddSingleton(services => new HttpChatTransport(
                HttpChatTransport.CreateHandler(),
                services.GetRequiredService<ISecretStore>(),
                HttpChatTransportOptions.Default))
            .AddSingleton<IChatTransport>(services => services.GetRequiredService<HttpChatTransport>())
            .AddSingleton<IModelCatalog>(services => services.GetRequiredService<HttpChatTransport>())
            .AddSingleton(services => new ConnectionTester(
                services.GetRequiredService<IChatTransport>(),
                () => Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency))
            .AddSingleton(_ => new SqliteDatabase(paths.DatabaseFile))
            .AddSingleton<IMediaItemRepository, SqliteMediaItemRepository>()
            .AddSingleton<ILibraryRepository, SqliteLibraryRepository>()
            .AddSingleton<IMediaServerRepository, SqliteMediaServerRepository>()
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
            .AddSingleton<ILocalFileAccess>(_ => SystemLocalFileAccess.Instance)
            .AddSingleton<LibraryScanner>()
            .AddSingleton(services => new LibraryService(
                services.GetRequiredService<ILibraryRepository>(),
                services.GetRequiredService<LibraryScanner>(),
                services.GetRequiredService<LibraryChanges>(),
                services.GetRequiredService<IDelay>(),
                services.GetRequiredService<IAppLog>(),
                path => new FileSystemLibraryWatcher(path),
                services.GetRequiredService<IServerSyncRunner>(),
                services.GetRequiredService<IMediaServerRepository>()))
            .AddSingleton<ILibraryService>(services => services.GetRequiredService<LibraryService>())
            .AddSingleton<IMediaProber, MpvMediaProber>()
            .AddSingleton<MediaProbeWorker>()
            .AddSingleton<IMetadataProvider>(services => new TmdbMetadataProvider(
                new SocketsHttpHandler
                {
                    ConnectTimeout = TimeSpan.FromSeconds(20),
                    AutomaticDecompression = DecompressionMethods.All
                },
                services.GetRequiredService<ISecretStore>(),
                services.GetRequiredService<IDelay>(),
                services.GetRequiredService<IAppLog>()))
            .AddSingleton<MetadataService>()
            .AddSingleton<IMetadataService>(services => services.GetRequiredService<MetadataService>())
            .AddSingleton<LocalFileVideoSourceFactory>()
            .AddSingleton<IVideoSourceFactory>(services => new MediaVideoSourceFactory(
                services.GetRequiredService<LocalFileVideoSourceFactory>(),
                services.GetRequiredService<IMediaServerRepository>(),
                services.GetRequiredService<MediaServerStates>(),
                services.GetRequiredService<IMediaServerClients>(),
                services.GetRequiredService<ISecretStore>(),
                services.GetRequiredService<MediaServerHttp>()))
            .AddSingleton<IMediaAvailability>(services => new MediaAvailabilityService(
                services.GetRequiredService<IMediaServerRepository>(), services.GetRequiredService<MediaServerStates>(),
                path => File.Exists(path) ? AvailabilityKind.Available : AvailabilityKind.MissingFile))
            .AddSingleton<IAudioDeviceCatalog, MpvAudioDeviceCatalog>()
            .AddSingleton<IDisplayCatalog>(_ => new WindowsDisplayCatalog(() =>
                WinRT.Interop.WindowNative.GetWindowHandle(((App)Microsoft.UI.Xaml.Application.Current).MainWindow)))
            .AddSingleton<IWatchHistoryRepository, SqliteWatchHistoryRepository>()
            .AddSingleton<ISubtitleTrackCache, SqliteSubtitleTrackCache>()
            .AddSingleton<ISubtitleChoiceRepository, SqliteSubtitleChoiceRepository>()
            .AddSingleton<IReferenceChoiceRepository, SqliteReferenceChoiceRepository>()
            .AddSingleton<ITranslationStore, SqliteTranslationStore>()
            .AddSingleton(services => new SqliteRequestTraceStore(
                services.GetRequiredService<SqliteDatabase>(),
                paths.RequestTracesDirectory,
                services.GetRequiredService<IAppLog>()))
            .AddSingleton<IRequestTraceStore>(services => services.GetRequiredService<SqliteRequestTraceStore>())
            .AddSingleton<ITranslationCacheMaintenance>(services => new SqliteTranslationCacheMaintenance(
                services.GetRequiredService<SqliteDatabase>(),
                services.GetRequiredService<SqliteRequestTraceStore>()))
            .AddSingleton<ISeriesContextStore, SqliteSeriesContextStore>()
            .AddSingleton<ISearchProvider>(services => new DeepSeekSearchProvider(
                HttpChatTransport.CreateHandler(),
                services.GetRequiredService<ISecretStore>(),
                HttpChatTransportOptions.Default))
            .AddSingleton(services => new SeriesContextPreparer(
                services.GetRequiredService<IChatTransport>(),
                services.GetRequiredService<ISearchProvider>(),
                services.GetRequiredService<ISeriesContextStore>(),
                services.GetRequiredService<ISettingsStore>(),
                services.GetRequiredService<IDelay>(),
                services.GetRequiredService<IClock>(),
                services.GetRequiredService<IAppLog>(),
                services.GetRequiredService<IRequestTraceStore>()))
            .AddSingleton<INetworkStatus, WindowsNetworkStatus>()
            .AddSingleton(services => new TranslationQueue(
                services.GetRequiredService<IChatTransport>(),
                services.GetRequiredService<ITranslationStore>(),
                () => services.GetRequiredService<LexiconHandle>().Lexicon,
                services.GetRequiredService<ISettingsStore>(),
                services.GetRequiredService<ISecretStore>(),
                services.GetRequiredService<IDelay>(),
                services.GetRequiredService<IClock>(),
                services.GetRequiredService<IAppLog>(),
                () => Random.Shared.NextDouble(),
                services.GetRequiredService<SeriesContextPreparer>(),
                services.GetRequiredService<ISeriesContextStore>(),
                services.GetRequiredService<IRequestTraceStore>(),
                services.GetRequiredService<INetworkStatus>()))
            .AddSingleton<ISubtitleSourceFactory>(services => new MediaSubtitleSourceFactory(
                Path.Combine(paths.Root, "Cache", "server-subtitles"),
                services.GetRequiredService<ILocalFileAccess>()))
            .AddSingleton<LexiconHandle>(services =>
            {
                var log = services.GetRequiredService<IAppLog>();
                var store = SqliteLexiconStore.TryOpen(Path.Combine(AppContext.BaseDirectory, "dict.db"), log);
                return new LexiconHandle(store is not null ? new StoreLexicon(store) : null, store);
            })
            .AddSingleton<SubtitleLoader>()
            .AddSingleton<PlaybackLauncher>()
            .AddSingleton<TranslationTasksViewModel>()
            .AddSingleton<ScanIndicatorViewModel>()
            .AddSingleton<ServerNoticeViewModel>()
            .AddSingleton<VideoFilePicker>()
            .AddSingleton<LibraryFolderPicker>()
            .AddSingleton<IAppUpdater, VelopackAppUpdater>()
            .AddSingleton(services =>
            {
                var queue = services.GetRequiredService<TranslationQueue>();
                return new UpdateViewModel(
                    services.GetRequiredService<IAppUpdater>(),
                    services.GetRequiredService<IUiDispatcher>(),
                    services.GetRequiredService<IDelay>(),
                    services.GetRequiredService<IAppLog>(),
                    services.GetRequiredService<ISettingsStore>(),
                    () => queue.ActiveJobs.Select(job => job.MediaId).Distinct(StringComparer.Ordinal).Count());
            })
            .AddSingleton(_ => new LibraryImages(paths.PostersDirectory, paths.FramesDirectory, File.Exists))
            .AddTransient<SettingsViewModel>()
            .AddTransient<DisplaySettingsViewModel>()
            .AddTransient<TranslationSettingsViewModel>()
            .AddTransient(services =>
            {
                var queue = services.GetRequiredService<TranslationQueue>();
                return new CacheSettingsViewModel(
                    services.GetRequiredService<ITranslationCacheMaintenance>(),
                    (key, sourceHash) => queue.TrackStatus(key, sourceHash, null),
                    queue.StopAndWaitAsync,
                    queue.Forget,
                    services.GetRequiredService<IAppLog>());
            })
            .AddTransient(services => new AboutViewModel(AppVersion.Informational, services.GetRequiredService<IAppUpdater>()))
            .AddTransient(services => new LibrarySettingsViewModel(
                services.GetRequiredService<ILibraryService>(),
                services.GetRequiredService<LibraryChanges>(),
                services.GetRequiredService<IUiDispatcher>(),
                Directory.Exists,
                TimeZoneInfo.Local,
                services.GetRequiredService<ISecretStore>(),
                services.GetRequiredService<IMetadataService>()))
            .AddTransient(services =>
            {
                var queue = services.GetRequiredService<TranslationQueue>();
                var choices = services.GetRequiredService<ISubtitleChoiceRepository>();
                return new HomeViewModel(
                    services.GetRequiredService<ILibraryRepository>(),
                    services.GetRequiredService<IWatchHistoryRepository>(),
                    services.GetRequiredService<IMediaItemRepository>(),
                    services.GetRequiredService<LibraryImages>(),
                    id => queue.StatusOf(id, choices.Find(id)?.TrackId),
                    services.GetRequiredService<IMediaAvailability>(),
                    TimeZoneInfo.Local,
                    services.GetRequiredService<IMediaServerRepository>(),
                    services.GetRequiredService<MediaServerStates>());
            })
            .AddTransient(services =>
            {
                var queue = services.GetRequiredService<TranslationQueue>();
                var images = services.GetRequiredService<LibraryImages>();
                var choices = services.GetRequiredService<ISubtitleChoiceRepository>();
                var items = services.GetRequiredService<IMediaItemRepository>();
                return new RecentViewModel(
                    services.GetRequiredService<IWatchHistoryRepository>(),
                    services.GetRequiredService<IMediaAvailability>(),
                    TimeZoneInfo.Local,
                    id => TranslationText.VideoStatus(queue.StatusOf(id, choices.Find(id)?.TrackId)),
                    id => images.Frame(items.Find(id)?.FrameFile ?? $"{id}.jpg"),
                    services.GetRequiredService<MediaServerStates>(),
                    services.GetRequiredService<IClock>());
            })
            .BuildServiceProvider();
        if (migration != LegacyMigration.NotNeeded)
            provider.GetRequiredService<IAppLog>().Write("data.migrate",
                $"result={(migration == LegacyMigration.Moved ? "moved" : "failed")}");
    }

    public IServiceProvider Provider => provider;
    public void Dispose() => provider.Dispose();
}
