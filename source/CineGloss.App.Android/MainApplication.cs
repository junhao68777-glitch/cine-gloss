using Android.App;
using Android.OS;
using Android.Runtime;
using CineGloss.Core.Abstractions;
using CineGloss.App.Android.Diagnostics;
using CineGloss.App.Android.Lexicon;
using CineGloss.App.Android.Translation;

namespace CineGloss.App.Android;

[Application]
public sealed class MainApplication(IntPtr handle, JniHandleOwnership transfer) : Application(handle, transfer)
{
    internal static AppServices Services { get; private set; } = null!;
#if CINEGLOSS_SELFTEST
    internal static Task ExitHistoryRecorded { get; private set; } = Task.CompletedTask;
#endif

    public override void OnCreate()
    {
        base.OnCreate();
        Services = new AppServices(FilesDir!.AbsolutePath);
        _ = Services.Get<CineGloss.Presentation.Shell.TranslationResultNotifier>();
        _ = Services.Get<TranslationServiceController>();
        Services.Get<AndroidLexicon>().Start();
        var log = Services.Get<IAppLog>();

        CrashRecorder.Install(log);
        var exitHistory = Task.Run(() => new ExitHistoryReader(this, log, Services.Get<ISettingsStore>())
            .RunAsync(CancellationToken.None));
#if CINEGLOSS_SELFTEST
        ExitHistoryRecorded = exitHistory;
#endif
        log.Write("app.started", $"version={AppVersion.Informational} android={Build.VERSION.Release}");
    }
}
