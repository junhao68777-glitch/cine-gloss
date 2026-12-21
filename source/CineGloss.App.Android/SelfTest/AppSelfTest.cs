using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Android.OS;
using Android.Util;
using CineGloss.Core.Abstractions;
using CineGloss.App.Android.Diagnostics;
using CineGloss.App.Android.Secrets;
using CineGloss.Core.MediaServers;
using CineGloss.Infrastructure.Storage;
using CineGloss.Presentation.Threading;
using CineGloss.Presentation.MediaServers;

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
            ("redact.url_ip", () => Task.FromResult(CheckLogRedaction())),
            ("tombstone.parse", () => Task.FromResult(CheckTombstoneParsing())),
            ("tombstone.empty", () => Task.FromResult(CheckEmptyTombstone())),
            ("share.zip", () => Task.FromResult(CheckShareZip(services))),
            ("secrets.roundtrip", () => Task.FromResult(CheckSecretsRoundtrip(services.Get<ISecretStore>()))),
            ("secrets.unreadable_is_missing", () => Task.FromResult(CheckUnreadableSecret(services))),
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

        await MainApplication.ExitHistoryRecorded;
        SelfTestDiagnostics.ReportCrashes(services);
        Log.Info(Tag, $"done failed={failures}");
    }

    public static async Task ConnectAsync(AppServices services, string address, string username, CancellationToken ct)
    {
        var model = services.Get<ConnectServerViewModel>();
        try
        {
            model.Address = address;
            await model.NextAsync(ct);
            Log.Info(Tag, $"connect=probe ok={model.Step == ConnectStep.Login}");
            if (model.Step != ConnectStep.Login)
                return;
            model.UserName = username;
            await model.LoginAsync(string.Empty, ct);
            Log.Info(Tag, $"connect=login ok={model.Step == ConnectStep.Libraries}");
            if (model.Step != ConnectStep.Libraries)
                return;
            foreach (var item in model.Libraries)
                item.IsSelected = true;
            Log.Info(Tag, $"connect=libraries ok={model.CanFinish}");
            await model.FinishAsync(ct);
            if (model.Step == ConnectStep.Done)
                Log.Info(Tag, $"connect=done servers={services.Get<IMediaServerRepository>().List().Count} libraries={model.Libraries.Count}");
        }
        catch (System.OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception error)
        {
            Log.Warn(Tag, $"connect=failed type={error.GetType().Name}");
        }
    }

    private static bool CheckSecretsRoundtrip(ISecretStore store)
    {
        var key = $"selftest-{Guid.NewGuid():N}";
        const string value = "selftest-value";
        try
        {
            store.Write(key, value);
            if (store.Read(key) != value)
                return false;
        }
        finally
        {
            store.Delete(key);
        }
        return store.Read(key) is null;
    }

    private static bool CheckUnreadableSecret(AppServices services)
    {
        var root = Path.Combine(services.Get<AppDataPaths>().Root, "SelfTest");
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, $"secrets-{Guid.NewGuid():N}.json");
        const string key = "selftest-unreadable";
        File.WriteAllText(path, JsonSerializer.Serialize(new Dictionary<string, string>
        {
            [key] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48))
        }));
        try
        {
            var store = new AndroidKeystoreSecretStore(path, services.Get<IAppLog>());
            return store.Read(key) is null &&
                JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path))?.ContainsKey(key) == false;
        }
        finally
        {
            File.Delete(path);
        }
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

    private static bool CheckLogRedaction()
    {
        const string input = "GET http://192.168.1.5:8096/Items?api_key=x failed at 10.0.0.2";
        return LogRedaction.Redact(input) == "GET <url> failed at <ip>";
    }

    private static bool CheckTombstoneParsing()
    {
        var summary = TombstoneSummary.TryParse(CreateTombstone());
        return summary is { Signal: 6, SignalName: "SIGABRT", AbortMessage: "boom", ThreadName: "main" } &&
               summary.Frames.Count == 1 &&
               summary.Frames[0].StartsWith("#00 pc 1234 /apex/libc.so (abort", StringComparison.Ordinal);
    }

    private static bool CheckEmptyTombstone()
    {
        return TombstoneSummary.TryParse(ReadOnlySpan<byte>.Empty) is null &&
               TombstoneSummary.TryParse([0x52, 0x80]) is null;
    }

    private static bool CheckShareZip(AppServices services)
    {
        var root = Path.Combine(services.Get<AppDataPaths>().Root, "SelfTest", $"share-{Guid.NewGuid():N}");
        var logsDirectory = Path.Combine(root, "logs");
        var outputDirectory = Path.Combine(root, "output");
        Directory.CreateDirectory(logsDirectory);
        File.WriteAllText(Path.Combine(logsDirectory, "one.log"), "one");
        File.WriteAllText(Path.Combine(logsDirectory, "two.log"), "two");
        try
        {
            var archive = LogSharing.CreateZip(logsDirectory, outputDirectory);
            using var zip = ZipFile.OpenRead(archive);
            return zip.Entries.Select(entry => entry.Name).Order(StringComparer.Ordinal)
                .SequenceEqual(["one.log", "two.log"], StringComparer.Ordinal);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static byte[] CreateTombstone()
    {
        var frame = CreateMessage(message =>
        {
            WriteVarintField(message, 1, 0x1234);
            WriteStringField(message, 4, "abort");
            WriteVarintField(message, 5, 0x12);
            WriteStringField(message, 6, "/apex/libc.so");
            WriteStringField(message, 8, "ab");
        });
        var mainThread = CreateMessage(message =>
        {
            WriteVarintField(message, 1, 7);
            WriteStringField(message, 2, "main");
            WriteBytesField(message, 4, frame);
        });
        var otherThread = CreateMessage(message =>
        {
            WriteVarintField(message, 1, 8);
            WriteStringField(message, 2, "worker");
        });
        var signal = CreateMessage(message =>
        {
            WriteVarintField(message, 1, 6);
            WriteStringField(message, 2, "SIGABRT");
        });
        var firstThreadEntry = CreateThreadEntry(7, mainThread);
        var secondThreadEntry = CreateThreadEntry(8, otherThread);
        return CreateMessage(message =>
        {
            WriteBytesField(message, 10, signal);
            WriteVarintField(message, 6, 7);
            WriteStringField(message, 14, "boom");
            WriteBytesField(message, 16, firstThreadEntry);
            WriteBytesField(message, 16, secondThreadEntry);
            WriteBytesField(message, 17, [1, 2, 3]);
        });
    }

    private static byte[] CreateThreadEntry(uint threadId, byte[] thread)
    {
        return CreateMessage(message =>
        {
            WriteVarintField(message, 1, threadId);
            WriteBytesField(message, 2, thread);
        });
    }

    private static byte[] CreateMessage(Action<Stream> write)
    {
        using var message = new MemoryStream();
        write(message);
        return message.ToArray();
    }

    private static void WriteStringField(Stream output, int field, string value) =>
        WriteBytesField(output, field, System.Text.Encoding.UTF8.GetBytes(value));

    private static void WriteBytesField(Stream output, int field, byte[] value)
    {
        WriteVarint(output, (ulong)(field << 3 | 2));
        WriteVarint(output, (ulong)value.Length);
        output.Write(value);
    }

    private static void WriteVarintField(Stream output, int field, ulong value)
    {
        WriteVarint(output, (ulong)(field << 3));
        WriteVarint(output, value);
    }

    private static void WriteVarint(Stream output, ulong value)
    {
        while (value >= 0x80)
        {
            output.WriteByte((byte)((value & 0x7f) | 0x80));
            value >>= 7;
        }
        output.WriteByte((byte)value);
    }

    private static bool CheckSuspend()
    {
        var suspend = System.Environment.GetEnvironmentVariable("MONO_THREADS_SUSPEND");
        Log.Info(Tag, $"suspend={suspend ?? "default"}");
        return suspend == "coop";
    }
}
