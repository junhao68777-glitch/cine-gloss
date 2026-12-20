using Android.App;
using Android.OS;
using Android.Runtime;
using CineGloss.Core.Abstractions;
using CineGloss.App.Android.Diagnostics;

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

        CrashRecorder.Install(log);
        _ = Task.Run(() => new ExitHistoryReader(this, log, Services.Get<ISettingsStore>())
            .RunAsync(CancellationToken.None));
        log.Write("app.started", $"version={AppVersion.Informational} android={Build.VERSION.Release}");
    }
}
