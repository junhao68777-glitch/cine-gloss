using CineGloss.App.Windows.Threading;
using CineGloss.Presentation.Threading;
using Microsoft.UI.Dispatching;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Playback;
using CineGloss.Infrastructure.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace CineGloss.App.Windows;

internal sealed class AppServices : IDisposable
{
    private readonly ServiceProvider provider;

    public AppServices(DispatcherQueue dispatcher)
    {
        var paths = AppDataPaths.ResolveForCurrentUser();
        paths.EnsureCreated();
        provider = new ServiceCollection()
            .AddSingleton(paths)
            .AddSingleton<IUiDispatcher>(new DispatcherQueueUiDispatcher(dispatcher))
            .AddSingleton<ITimerFactory>(new DispatcherQueueTimerFactory(dispatcher))
            .AddSingleton<IClock, SystemClock>()
            .AddSingleton<IAppLog>(services => new FileAppLog(paths.LogsDirectory, services.GetRequiredService<IClock>()))
            .AddSingleton<ISettingsStore>(_ => new JsonSettingsStore(paths.SettingsFile))
            .AddSingleton(_ => new SqliteDatabase(paths.DatabaseFile))
            .AddSingleton<IMediaItemRepository, SqliteMediaItemRepository>()
            .AddSingleton<IVideoSourceFactory, LocalFileVideoSourceFactory>()
            .BuildServiceProvider();
    }

    public IServiceProvider Provider => provider;
    public void Dispose() => provider.Dispose();
}
