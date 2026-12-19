using Android.OS;
using Android.Util;
using CineGloss.Core.Abstractions;
using CineGloss.Infrastructure.Storage;
using CineGloss.Presentation.Threading;

namespace CineGloss.App.Android.SelfTest;

internal static class AppSelfTest
{
    private const string Tag = "CGSELFTEST";

    public static async Task RunAsync(AppServices services)
    {
        var checks = new (string Name, Func<Task<bool>> Run)[]
        {
            ("dispatcher", () => CheckDispatcherAsync(services.Get<IUiDispatcher>())),
            ("timer-once", () => CheckOnceAsync(services.Get<ITimerFactory>())),
            ("timer-repeat", () => CheckRepeatAsync(services.Get<ITimerFactory>())),
            ("settings", () => Task.FromResult(CheckSettings(services))),
            ("database", () => Task.FromResult(CheckDatabase(services.Get<SqliteDatabase>()))),
            ("log", () => Task.FromResult(CheckLog(services))),
            ("suspend", () => Task.FromResult(CheckSuspend()))
        };

        var failures = 0;
        foreach (var (name, run) in checks)
        {
            bool ok;
            try
            {
                ok = await run();
            }
            catch (Exception exception)
            {
                Log.Warn(Tag, $"check={name} type={exception.GetType().Name}");
                ok = false;
            }

            if (!ok)
                failures++;
            Log.Info(Tag, $"check={name} ok={(ok ? "true" : "false")}");
        }

        Log.Info(Tag, $"done failed={failures}");
    }

    private static async Task<bool> CheckDispatcherAsync(IUiDispatcher dispatcher)
    {
        var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        await Task.Run(() => dispatcher.Post(() => result.TrySetResult(Looper.MyLooper() == Looper.MainLooper)));
        return await result.Task.WaitAsync(TimeSpan.FromSeconds(2));
    }

    private static async Task<bool> CheckOnceAsync(ITimerFactory factory)
    {
        using var timer = factory.Create(TimeSpan.FromMilliseconds(100), repeating: false);
        var count = 0;
        var wasStopped = false;
        timer.Tick += (_, _) =>
        {
            count++;
            wasStopped = !timer.IsRunning;
        };
        timer.Start();
        await Task.Delay(500);
        return count == 1 && wasStopped && !timer.IsRunning;
    }

    private static async Task<bool> CheckRepeatAsync(ITimerFactory factory)
    {
        using var timer = factory.Create(TimeSpan.FromMilliseconds(50), repeating: true);
        var count = 0;
        var threeTicks = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        timer.Tick += (_, _) =>
        {
            if (++count == 3)
                threeTicks.TrySetResult();
        };
        timer.Start();
        await threeTicks.Task.WaitAsync(TimeSpan.FromSeconds(2));
        timer.Stop();
        var countAtStop = count;
        await Task.Delay(300);
        return countAtStop >= 3 && count == countAtStop && !timer.IsRunning;
    }

    private static bool CheckSettings(AppServices services)
    {
        var file = services.Get<AppDataPaths>().SettingsFile;
        services.Get<ISettingsStore>().Update(settings => settings);
        if (!File.Exists(file))
            return false;

        var before = File.ReadAllText(file);
        new JsonSettingsStore(file).Update(settings => settings);
        return File.ReadAllText(file) == before && !File.Exists(file + ".bad");
    }

    private static bool CheckDatabase(SqliteDatabase database)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1";
        return command.ExecuteScalar() is 1L;
    }

    private static bool CheckLog(AppServices services)
    {
        var date = services.Get<IClock>().UtcNow.ToLocalTime();
        var directory = services.Get<AppDataPaths>().LogsDirectory;
        var file = new FileInfo(Path.Combine(directory, FormattableString.Invariant($"cinegloss-{date:yyyyMMdd}.log")));
        return file.Exists && file.Length > 0;
    }

    private static bool CheckSuspend()
    {
        var suspend = System.Environment.GetEnvironmentVariable("MONO_THREADS_SUSPEND");
        Log.Info(Tag, $"suspend={suspend ?? "default"}");
        return suspend == "coop";
    }
}
