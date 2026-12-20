using Android.App;
using Android.OS;
using Android.Runtime;
using Android.Util;
using CineGloss.Core.Abstractions;

namespace CineGloss.App.Android;

[Application]
public sealed class MainApplication(IntPtr handle, JniHandleOwnership transfer) : Application(handle, transfer)
{
    internal static AppServices Services { get; private set; } = null!;

    public override void OnCreate()
    {
        base.OnCreate();
        Services = new AppServices(FilesDir!.AbsolutePath);
        var log = Services.Get<IAppLog>();

        AppDomain.CurrentDomain.UnhandledException += (_, args) => WriteCrash(log, args.ExceptionObject);
        AndroidEnvironment.UnhandledExceptionRaiser += (_, args) => WriteCrash(log, args.Exception);
        log.Write("app.started", $"version={AppVersion.Informational} android={Build.VERSION.Release}");
    }

    private static void WriteCrash(IAppLog log, object failure)
    {
        var fields = $"type={failure.GetType().Name}";
        try
        {
            log.Write("app.crashed", fields);
        }
        catch (IOException)
        {
            Log.Error("CineGloss", $"app.crashed {fields}");
        }
        catch (UnauthorizedAccessException)
        {
            Log.Error("CineGloss", $"app.crashed {fields}");
        }
    }
}
