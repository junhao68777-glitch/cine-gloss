using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using AndroidX.Core.App;
using CineGloss.App.Android.Home;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation.Queue;

namespace CineGloss.App.Android.Translation;

[Service(Name = "com.cinegloss.app.TranslationForegroundService", Exported = false,
    ForegroundServiceType = ForegroundService.TypeDataSync)]
public sealed class TranslationForegroundService : Service
{
    public const string ChannelId = "translation_progress";
    public const int NotificationId = 4101;
    public const string ExtraTitle = "translation_title";

    public override IBinder? OnBind(Intent? intent) => null;

    public override void OnCreate()
    {
        base.OnCreate();
        EnsureChannel();
    }

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        var title = intent?.GetStringExtra(ExtraTitle);
        if (string.IsNullOrWhiteSpace(title))
            title = "正在翻译字幕";

        var notification = BuildNotification(title);
        try
        {
            StartForeground(NotificationId, notification, ForegroundService.TypeDataSync);
        }
        catch (Exception ex)
        {
            MainApplication.Services.Get<IAppLog>().Write("translation.service", $"start_foreground_failed={ex.GetType().Name}");
            StopSelf(startId);
        }
        return StartCommandResult.NotSticky;
    }

    public override void OnTimeout(int startId, ForegroundService fgsType)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(35))
            base.OnTimeout(startId, fgsType);
        MainApplication.Services.Get<IAppLog>().Write("translation.service", $"timeout type={(int)fgsType}");
        StopAllAndSelf(startId);
    }

    public override void OnTaskRemoved(Intent? rootIntent)
    {
        MainApplication.Services.Get<IAppLog>().Write("translation.service", "task_removed");
        StopAllAndSelf(startId: null);
        base.OnTaskRemoved(rootIntent);
    }

    private void StopAllAndSelf(int? startId)
    {
        MainApplication.Services.Get<TranslationQueue>().StopAll();
        StopForeground(StopForegroundFlags.Remove);
        if (startId is { } id)
            StopSelf(id);
        else
            StopSelf();
    }

    private void EnsureChannel()
    {
        if (GetSystemService(NotificationService) is not NotificationManager manager)
            return;
        if (manager.GetNotificationChannel(ChannelId) is not null)
            return;
        using var channel = new NotificationChannel(ChannelId, "正在翻译", NotificationImportance.Low)
        {
            Description = "翻译字幕时保持在后台运行"
        };
        channel.SetSound(null, null);
        channel.EnableVibration(false);
        channel.EnableLights(false);
        manager.CreateNotificationChannel(channel);
    }

    private Notification BuildNotification(string text)
    {
        using var openIntent = new Intent(this, typeof(MainActivity));
        openIntent.SetFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        var pending = PendingIntent.GetActivity(this, 0, openIntent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);

        using var builder = new NotificationCompat.Builder(this, ChannelId);
        builder.SetSmallIcon(global::Android.Resource.Drawable.StatSysDownload)!
            .SetContentTitle("CineGloss · 正在翻译")!
            .SetContentText(text)!
            .SetOngoing(true)!
            .SetSilent(true)!
            .SetOnlyAlertOnce(true)!
            .SetForegroundServiceBehavior(NotificationCompat.ForegroundServiceImmediate)!
            .SetContentIntent(pending);
        return builder.Build()!;
    }
}
