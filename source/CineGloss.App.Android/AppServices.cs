using Android.App;
using Android.Content;
using Build = Android.OS.Build;
using CineGloss.App.Android.Lexicon;
using CineGloss.App.Android.LocalFiles;
using CineGloss.App.Android.Player;
using CineGloss.App.Android.Playback;
using CineGloss.App.Android.Playback.Probe;
using CineGloss.App.Android.Secrets;
using CineGloss.App.Android.Threading;
using CineGloss.App.Android.Ui.Images;
using CineGloss.App.Android.Updates;
using CineGloss.App.Android.Translation;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;
using CineGloss.Core.SeriesContext;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Core.Translation.Tracing;
using CineGloss.Infrastructure.Library;
using CineGloss.Infrastructure.Metadata;
using CineGloss.Infrastructure.MediaServers;
using CineGloss.Infrastructure.MediaServers.Http;
using CineGloss.Infrastructure.Playback;
using CineGloss.Infrastructure.Storage;
using CineGloss.Infrastructure.Subtitles;
using CineGloss.Infrastructure.Threading;
using CineGloss.Infrastructure.Updates;
using CineGloss.Infrastructure.Translation;
using CineGloss.Presentation.MediaServers;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Recent;
using CineGloss.Presentation.Settings;
using CineGloss.Presentation.Shell;
using CineGloss.Presentation.Text;
using CineGloss.Presentation.Threading;
using Microsoft.Extensions.DependencyInjection;

namespace CineGloss.App.Android;

internal sealed class AppServices : IDisposable
{
    private readonly ServiceProvider provider;
    private bool openingPlayback;
#if CINEGLOSS_SELFTEST
    private CancellationTokenSource? playerScriptCts;
#endif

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
            .AddSingleton(services => new AndroidLexicon(
                global::Android.App.Application.Context,
                Path.Combine(paths.Root, "Lexicon"),
                services.GetRequiredService<IUiDispatcher>(),
                services.GetRequiredService<IAppLog>()))
            .AddSingleton(services => new PlayerHost(global::Android.App.Application.Context,
                services.GetRequiredService<IUiDispatcher>(), services.GetRequiredService<ITimerFactory>(),
                services.GetRequiredService<IAppLog>(), services.GetRequiredService<IWatchHistoryRepository>(),
                services.GetRequiredService<ISettingsStore>(), services.GetRequiredService<IClock>(),
                services.GetRequiredService<IPlaybackReporter>(),
                services.GetRequiredService<ISubtitleSourceFactory>(),
                services.GetRequiredService<SubtitleLoader>(),
                services.GetRequiredService<ISubtitleChoiceRepository>(),
                services.GetRequiredService<AndroidLexicon>(),
                services.GetRequiredService<TranslationQueue>(),
                services.GetRequiredService<IMediaItemRepository>(),
                services.GetRequiredService<IReferenceChoiceRepository>(),
                services.GetRequiredService<IModelCatalog>(),
                services.GetRequiredService<IRequestTraceStore>()))
#if CINEGLOSS_SELFTEST
            .AddSingleton(services => new SelfTest.BypassSubtitleCache(
                new SqliteSubtitleTrackCache(services.GetRequiredService<SqliteDatabase>())))
            .AddSingleton<ISubtitleTrackCache>(services => services.GetRequiredService<SelfTest.BypassSubtitleCache>())
#else
            .AddSingleton<ISubtitleTrackCache, SqliteSubtitleTrackCache>()
#endif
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
            .AddSingleton(services => new HttpChatTransport(
                HttpChatTransport.CreateHandler(),
                services.GetRequiredService<ISecretStore>(),
                HttpChatTransportOptions.Default))
            .AddSingleton<IChatTransport>(services => services.GetRequiredService<HttpChatTransport>())
            .AddSingleton<IModelCatalog>(services => services.GetRequiredService<HttpChatTransport>())
            .AddSingleton(services => new ConnectionTester(
                services.GetRequiredService<IChatTransport>(),
                () => System.Diagnostics.Stopwatch.GetTimestamp() * 1000 / System.Diagnostics.Stopwatch.Frequency))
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
            .AddSingleton<INetworkStatus>(_ => new AndroidNetworkStatus(global::Android.App.Application.Context))
            .AddSingleton(services => new TranslationQueue(
                services.GetRequiredService<IChatTransport>(),
                services.GetRequiredService<ITranslationStore>(),
                () => services.GetRequiredService<AndroidLexicon>().Lexicon,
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
            .AddSingleton<TranslationNotifications>(_ => new TranslationNotifications(global::Android.App.Application.Context))
            .AddSingleton<ITranslationResultSink>(services => services.GetRequiredService<TranslationNotifications>())
            .AddSingleton(services => new TranslationResultNotifier(
                services.GetRequiredService<TranslationQueue>(),
                services.GetRequiredService<ITranslationResultSink>(),
                job => VideoNameText.For(services.GetRequiredService<IMediaItemRepository>().Find(job.MediaId), job.Title),
                mediaId => string.Equals(services.GetRequiredService<PlayerHost>().WatchingMediaId, mediaId, StringComparison.Ordinal)))
            .AddSingleton(services => new TranslationServiceController(
                global::Android.App.Application.Context,
                services.GetRequiredService<TranslationQueue>(),
                services.GetRequiredService<IAppLog>()))
            .AddSingleton(services => new TranslationTasksViewModel(
                services.GetRequiredService<TranslationQueue>(),
                services.GetRequiredService<IUiDispatcher>(),
                job => VideoNameText.For(services.GetRequiredService<IMediaItemRepository>().Find(job.MediaId), job.Title)))
            .AddSingleton(services =>
            {
                var queue = services.GetRequiredService<TranslationQueue>();
                var choices = services.GetRequiredService<ISubtitleChoiceRepository>();
                var cache = new TranslationStatusCache(queue, id => queue.StatusOf(id, choices.Find(id)?.TrackId));
                services.GetRequiredService<ISettingsStore>().Changed += (_, _) => cache.Clear();
                return cache;
            })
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
            .AddSingleton(services => new AddedSubtitles(
                services.GetRequiredService<SqliteDatabase>(),
                Path.Combine(paths.Root, "subtitles"),
                services.GetRequiredService<ISubtitleTrackCache>(),
                services.GetRequiredService<IClock>()))
            .AddSingleton<ISubtitleSourceFactory>(services =>
                new MediaSubtitleSourceFactory(
                    Path.Combine(paths.Root, "Cache", "server-subtitles"),
                    services.GetRequiredService<ILocalFileAccess>(),
                    services.GetRequiredService<AddedSubtitles>()))
            .AddSingleton<SubtitleLoader>()
            .AddSingleton<ISettingsStore>(_ => new JsonSettingsStore(paths.SettingsFile))
            .AddSingleton(_ => new SqliteDatabase(paths.DatabaseFile))
            .AddSingleton<ISecretStore>(services =>
                new AndroidKeystoreSecretStore(Path.Combine(dataRoot, "secrets.json"), services.GetRequiredService<IAppLog>()))
            .AddSingleton<IAppUpdater, NoAppUpdater>()
            .AddSingleton(services => new AboutViewModel(AppVersion.Informational, services.GetRequiredService<IAppUpdater>()))
#if CINEGLOSS_SELFTEST
            .AddSingleton(_ => new SelfTest.UpdateSelfTest(new GitHubReleaseFeed(GitHubReleaseFeed.CreateHandler())))
            .AddSingleton<IReleaseFeed>(services => services.GetRequiredService<SelfTest.UpdateSelfTest>())
#else
            .AddSingleton<IReleaseFeed>(_ => new GitHubReleaseFeed(GitHubReleaseFeed.CreateHandler()))
#endif
            .AddSingleton(services => new ReleaseUpdateViewModel(
                AppVersion.Informational,
                services.GetRequiredService<IReleaseFeed>(),
                services.GetRequiredService<IUiDispatcher>(),
                services.GetRequiredService<IDelay>(),
                services.GetRequiredService<IAppLog>()))
            .AddSingleton<MediaServerHttp>()
            .AddSingleton(services => CreateClientOptions(services.GetRequiredService<ISettingsStore>()))
            .AddSingleton<JellyfinClient>()
            .AddSingleton<EmbyClient>()
            .AddSingleton<IMediaServerClients, MediaServerClients>()
            .AddSingleton<IServerProbe, ServerTypeProbe>()
            .AddSingleton<ILocalGrantStore, SqliteLocalGrantStore>()
            .AddSingleton(services => new SafLocalFileAccess(
                global::Android.App.Application.Context,
                services.GetRequiredService<ILocalGrantStore>()))
            .AddSingleton<ILocalFileAccess>(services => services.GetRequiredService<SafLocalFileAccess>())
            .AddSingleton<LocalGrantStates>()
            .AddSingleton<LocalFileOpener>()
            .AddSingleton<LocalFolders>()
            .AddSingleton(services => new LocalMediaActions(
                global::Android.App.Application.Context,
                services.GetRequiredService<LocalFileOpener>(),
                services.GetRequiredService<LocalFolders>(),
                services.GetRequiredService<ILocalGrantStore>(),
                services.GetRequiredService<LocalGrantStates>(),
                services.GetRequiredService<IWatchHistoryRepository>(),
                services.GetRequiredService<AddedSubtitles>(),
                services.GetRequiredService<IAppLog>()))
            .AddSingleton(services => new LocalFolderListViewModel(
                services.GetRequiredService<ILibraryService>(),
                services.GetRequiredService<ILocalGrantStore>(),
                services.GetRequiredService<LibraryChanges>(),
                services.GetRequiredService<IUiDispatcher>(),
                id => services.GetRequiredService<LocalGrantStates>().IsGrantAccessible(id),
                TimeZoneInfo.Local))
            .AddSingleton<LocalFileVideoSourceFactory>()
            .AddSingleton<SafVideoSourceFactory>()
            .AddSingleton<IVideoSourceFactory>(services => new MediaVideoSourceFactory(
                services.GetRequiredService<SafVideoSourceFactory>(),
                services.GetRequiredService<IMediaServerRepository>(),
                services.GetRequiredService<MediaServerStates>(),
                services.GetRequiredService<IMediaServerClients>(),
                services.GetRequiredService<ISecretStore>(),
                services.GetRequiredService<MediaServerHttp>()))
            .AddSingleton<PlaybackLauncher>()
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
            .AddSingleton(services => new Media3MediaProber(
                global::Android.App.Application.Context,
                services.GetRequiredService<SafLocalFileAccess>()))
            .AddSingleton<IMediaProber>(services => services.GetRequiredService<Media3MediaProber>())
            .AddSingleton<MediaProbeWorker>()
            .AddSingleton<ProbeSchedule>()
            .AddSingleton<IMetadataProvider>(services =>
            {
                var secrets = services.GetRequiredService<ISecretStore>();
                var handler = TmdbMetadataProvider.CreateHandler();
#if CINEGLOSS_SELFTEST
                handler = SelfTest.TmdbSelfTest.WrapHandler(handler, secrets);
#endif
                return new TmdbMetadataProvider(
                    handler,
                    secrets,
                    services.GetRequiredService<IDelay>(),
                    services.GetRequiredService<IAppLog>());
            })
            .AddSingleton<MetadataService>()
            .AddSingleton<IMetadataService>(services => services.GetRequiredService<MetadataService>())
            .AddSingleton(services =>
            {
                var handler = TmdbMetadataProvider.CreateHandler();
#if CINEGLOSS_SELFTEST
                handler = SelfTest.TmdbSelfTest.WrapHandler(handler, services.GetRequiredService<ISecretStore>());
#endif
                return new RemoteThumbnails(global::Android.App.Application.Context, handler);
            })
            .AddTransient<TmdbSettingsViewModel>()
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
            .AddSingleton<Func<string, VideoTranslationStatus>>(services =>
                id => services.GetRequiredService<TranslationStatusCache>().Of(id))
            .AddSingleton(TimeZoneInfo.Local)
            .AddSingleton<IMediaAvailability>(services => new MediaAvailabilityService(
                services.GetRequiredService<IMediaServerRepository>(), services.GetRequiredService<MediaServerStates>(),
                services.GetRequiredService<LocalGrantStates>().Check))
            .AddTransient<HomeViewModel>()
            .AddTransient(services =>
            {
                var images = services.GetRequiredService<LibraryImages>();
                var items = services.GetRequiredService<IMediaItemRepository>();
                var statuses = services.GetRequiredService<TranslationStatusCache>();
                return new RecentViewModel(
                    services.GetRequiredService<IWatchHistoryRepository>(), services.GetRequiredService<IMediaAvailability>(),
                    TimeZoneInfo.Local,
                    translationStatus: id => TranslationText.VideoStatus(statuses.Of(id)),
                    frameImage: id => images.Frame(items.Find(id)?.FrameFile ?? $"{id}.jpg"),
                    states: services.GetRequiredService<MediaServerStates>(), clock: services.GetRequiredService<IClock>());
            })
            .AddSingleton(services => new ScanIndicatorViewModel(services.GetRequiredService<ILibraryService>(),
                services.GetRequiredService<IUiDispatcher>(), services.GetRequiredService<ITimerFactory>(), "下次同步时再试"))
            .AddTransient<SearchViewModel>()
            .AddSingleton<ServerNoticeViewModel>()
            .AddSingleton<Shell.SyncCoordinator>()
            .BuildServiceProvider();
    }

    public T Get<T>() where T : notnull => provider.GetRequiredService<T>();

    public PosterWallViewModel CreatePosterWall(MediaKind kind) => new(kind, Get<ILibraryRepository>(),
        Get<LibraryImages>(), Get<Func<string, VideoTranslationStatus>>(), Get<MediaServerStates>());

    public TitleDetailViewModel CreateDetail(long id) => new(id, Get<ILibraryRepository>(),
        Get<IWatchHistoryRepository>(), Get<LibraryImages>(), Get<Func<string, VideoTranslationStatus>>(),
        Get<IMediaAvailability>(), Get<MediaServerStates>(),
        path => Get<LocalGrantStates>().Check(path) == AvailabilityKind.Available);

    public RematchViewModel CreateRematch(long id, MediaKind kind, string query) =>
        new(id, kind, query, Get<IMetadataService>());
    public Task OpenTranslationAsync(Activity activity, string mediaId, string? trackId, Action<string> showMessage,
        Action? openLibrarySettings = null)
    {
        var item = Get<IMediaItemRepository>().Find(mediaId);
        if (item is null)
        {
            if (!activity.IsFinishing && !activity.IsDestroyed)
                ShowPlaybackNotice(activity, "找不到源文件", string.Empty);
            return Task.CompletedTask;
        }
        return OpenPlaybackAsync(activity, item.Path, fromStart: false, showMessage, openLibrarySettings,
            openTranslation: true, translationTrackId: trackId);
    }

    public async Task OpenPlaybackAsync(Activity activity, string path, bool fromStart, Action<string> showMessage,
        Action? openLibrarySettings = null, int? audioIndex = null,
        bool openTranslation = false, string? translationTrackId = null)
    {
        if (openingPlayback || activity.IsFinishing || activity.IsDestroyed)
            return;

        openingPlayback = true;
        var host = Get<PlayerHost>();
        try
        {
            if (LocalFilePath.TryParse(path, out _, out _))
                await Get<LocalGrantStates>().VerifyAsync(path);
            if (activity.IsFinishing || activity.IsDestroyed)
                return;

            var launch = Get<PlaybackLauncher>().Prepare(path, fromStart);
            if (launch is LaunchResult.Ready ready)
            {
                if (ready.Session.Source is ServerVideoSource remote &&
                    !await MeteredNetworkPrompt.ConfirmAsync(activity, Get<ISettingsStore>(), remote.Media.Size))
                    return;
                if (activity.IsFinishing || activity.IsDestroyed)
                    return;

                var session = openTranslation
                    ? ready.Session with { OpenTranslationPanel = true }
                    : ready.Session;
                await host.BeginAsync(session);
                if (activity.IsFinishing || activity.IsDestroyed)
                {
                    await host.CloseAsync();
                    return;
                }

                if (audioIndex is { } index && index >= 0 && host.Current is { } model)
                    _ = SelectAudioAfterOpenAsync(host, model, index);

                using var intent = openTranslation
                    ? TranslationLink.For(activity, typeof(PlayerActivity), session.MediaId, translationTrackId)
                    : new Intent(activity, typeof(PlayerActivity));
                intent.PutExtra("media_path", path);
                intent.PutExtra("from_start", fromStart);
                activity.StartActivity(intent);
            }
            else if (launch is LaunchResult.Unavailable unavailable)
            {
                switch (unavailable.Availability.Kind)
                {
                    case AvailabilityKind.ServerExpired:
                        ShowPlaybackNotice(activity, "登录已失效",
                            $"服务器“{unavailable.Availability.ServerName}”的登录已失效",
                            openLibrarySettings, "去重新登录");
                        break;
                    case AvailabilityKind.ServerOffline:
                        ShowPlaybackNotice(activity, "服务器离线",
                            $"服务器“{unavailable.Availability.ServerName}”现在连不上");
                        break;
                    case AvailabilityKind.FolderUnavailable:
                        ShowPlaybackNotice(activity, "文件夹无法访问",
                            "请在设置 → 媒体库里重新选择或添加这个文件夹。",
                            openLibrarySettings, "去设置");
                        break;
                    case AvailabilityKind.NeedsRepick:
                        RepickPrompt.Show(
                            activity,
                            path,
                            Get<IMediaItemRepository>(),
                            Get<IWatchHistoryRepository>(),
                            () =>
                            {
                                if (activity is Home.MainActivity main)
                                    main.StartRepickFilePicker(path);
                                else
                                    DocumentPicks.PickVideo(activity, DocumentPicks.RepickFile);
                            });
                        break;
                    default:
                        ShowPlaybackNotice(activity, "找不到源文件", string.Empty);
                        break;
                }
            }
            else
            {
                ShowPlaybackNotice(activity, "找不到源文件", string.Empty);
            }
        }
        catch (PlaybackOpenException error)
        {
            if (!activity.IsFinishing && !activity.IsDestroyed)
                showMessage(error.Message);
        }
        catch (OperationCanceledException) { }
        finally { openingPlayback = false; }
    }

#if CINEGLOSS_SELFTEST
    public async Task OpenSelfTestPlaybackAsync(Activity activity, string title, string? episode, int? audioIndex,
        bool bypassSubtitleCache = false, string? playerScript = null)
    {
        var log = Get<IAppLog>();
        var library = Get<ILibraryRepository>();
        var availability = Get<IMediaAvailability>();
        var titles = library.ListTitles(MediaKind.Movie).Concat(library.ListTitles(MediaKind.Tv))
            .Where(entry => entry.Title.Contains(title, StringComparison.OrdinalIgnoreCase));
        var files = titles.SelectMany(entry => library.GetTitle(entry.Id)?.Files ?? []);
        if (episode is not null)
        {
            var parts = episode.Split('x', 'X');
            if (parts.Length != 2 || !int.TryParse(parts[0], out var season) || !int.TryParse(parts[1], out var number))
            {
                log.Write("playback.selftest", "result=invalid_episode");
                return;
            }
            files = files.Where(file => file.Season == season && file.Episode == number);
        }

        var file = files.FirstOrDefault(file => availability.Check(file.Path).Kind == AvailabilityKind.Available);
        if (file is null)
        {
            log.Write("playback.selftest", "result=no_available_match");
            return;
        }

        playerScriptCts?.Cancel();
        playerScriptCts?.Dispose();
        playerScriptCts = null;
        Get<SelfTest.BypassSubtitleCache>().Bypass = bypassSubtitleCache;

        await OpenPlaybackAsync(activity, file.Path, fromStart: true,
            _ => log.Write("playback.selftest", "result=open_failed"), audioIndex: audioIndex);

        if (playerScript == "nav")
        {
            var cts = new CancellationTokenSource();
            playerScriptCts = cts;
            _ = SelfTest.PlayerScript.RunNavAsync(Get<PlayerHost>(), Get<IUiDispatcher>(), log, cts.Token);
        }
        else if (playerScript == "lookup")
        {
            var cts = new CancellationTokenSource();
            playerScriptCts = cts;
            _ = SelfTest.PlayerScript.RunLookupAsync(Get<PlayerHost>(), Get<IUiDispatcher>(), log, cts.Token);
        }
    }
#endif

    private static void ShowPlaybackNotice(Activity activity, string title, string message,
        Action? action = null, string actionLabel = "去重新登录")
    {
        var overlay = new Ui.Controls.Dialog(activity);
        overlay.SetContent(title, message);
        var window = new Dialog(activity);
        window.RequestWindowFeature((int)global::Android.Views.WindowFeatures.NoTitle);
        window.SetContentView(overlay);
        window.Window?.SetBackgroundDrawableResource(global::Android.Resource.Color.Transparent);

        var ok = new Ui.Controls.PillButton(activity) { Label = "确定" };
        ok.Click += (_, _) => window.Dismiss();
        overlay.AddAction(ok);
        if (action is not null)
        {
            var button = new Ui.Controls.PillButton(activity) { Label = actionLabel };
            button.Click += (_, _) => { window.Dismiss(); action(); };
            overlay.AddAction(button);
        }
        window.Show();
        window.Window?.SetLayout(-1, -1);
    }

    public void Dispose() => provider.Dispose();

    private async Task SelectAudioAfterOpenAsync(PlayerHost host, Presentation.Player.PlayerViewModel model, int index)
    {
        try
        {
            await host.Opening;
        }
        catch
        {
            return;
        }
        Get<IUiDispatcher>().Post(() =>
        {
            if (host.Current == model && index < model.AudioTracks.Count)
                model.SelectAudioTrack(model.AudioTracks[index].Id);
        });
    }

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
