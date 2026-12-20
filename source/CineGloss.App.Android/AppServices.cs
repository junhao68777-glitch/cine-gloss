using CineGloss.App.Android.Threading;
using CineGloss.Core.Abstractions;
using CineGloss.Infrastructure.Storage;
using CineGloss.Infrastructure.Threading;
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
            .BuildServiceProvider();
    }

    public T Get<T>() where T : notnull => provider.GetRequiredService<T>();

    public void Dispose() => provider.Dispose();
}
