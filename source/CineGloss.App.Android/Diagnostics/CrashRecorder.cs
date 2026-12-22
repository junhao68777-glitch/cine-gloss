using System.Runtime.CompilerServices;
using System.Text.Json;
using Android.Runtime;
using Android.Util;
using CineGloss.Core.Abstractions;

namespace CineGloss.App.Android.Diagnostics;

internal sealed class CrashRecorder
{
    private static readonly ConditionalWeakTable<object, object> Recorded = new();
    private static readonly object Gate = new();
    private static bool installed;

    public static void Install(IAppLog log)
    {
        lock (Gate)
        {
            if (installed)
                return;
            installed = true;
        }

        AppDomain.CurrentDomain.UnhandledException += (_, args) => Write(log, args.ExceptionObject, "appdomain");
        AndroidEnvironment.UnhandledExceptionRaiser += (_, args) => Write(log, args.Exception, "android");
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Write(log, args.Exception, "task");
            args.SetObserved();
        };
    }

    private static void Write(IAppLog log, object failure, string source)
    {
        if (failure is null)
            return;

        lock (Gate)
        {
            if (Recorded.TryGetValue(failure, out _))
                return;
            Recorded.Add(failure, new object());
        }

        var exception = failure as Exception;
        var message = JsonSerializer.Serialize(LogRedaction.Redact(exception?.Message ?? string.Empty));
        var stack = JsonSerializer.Serialize(LogRedaction.Redact(exception?.StackTrace ?? string.Empty));
        try
        {
            log.Write("app.crash", $"type={failure.GetType().Name} message={message} stack={stack} source={source}");
        }
        catch (Exception writeFailure) when (writeFailure is IOException or UnauthorizedAccessException)
        {
            Log.Error("CineGloss", $"app.crash type={failure.GetType().Name} source={source}");
        }
    }
}
