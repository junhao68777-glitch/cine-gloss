using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Shell;
using CineGloss.Presentation.Text;
using CineGloss.Presentation.Threading;

namespace CineGloss.App.Android.Translation;

[Service(Name = "com.cinegloss.app.TranslationForegroundService", Exported = false,
    ForegroundServiceType = ForegroundService.TypeDataSync)]
public sealed class TranslationForegroundService : Service
{
    public const string ChannelId = TranslationNotifications.ProgressChannelId;
    public const int NotificationId = TranslationNotifications.ProgressNotificationId;
    public const string ExtraTitle = "translation_title";

    private static TranslationForegroundService? running;

    private TranslationQueue? queue;
    private TranslationNotifications? notifications;
    private IMediaItemRepository? mediaItems;
    private IUiDispatcher? dispatcher;
    private ReloadThrottle? throttle;
    private bool destroyed;

    public override IBinder? OnBind(Intent? intent) => null;

    public static void RefreshIfRunning()
    {
        if (running is { destroyed: false } service)
            service.dispatcher?.Post(service.RefreshNotification);
    }

    public override void OnCreate()
    {
        base.OnCreate();
        var services = MainApplication.Services;
        queue = services.Get<TranslationQueue>();
        notifications = services.Get<TranslationNotifications>();
        mediaItems = services.Get<IMediaItemRepository>();
        dispatcher = services.Get<IUiDispatcher>();
        notifications.EnsureChannels();
        throttle = new ReloadThrottle(services.Get<ITimerFactory>(), TimeSpan.FromSeconds(1), RefreshNotification);
        queue.Changed += OnQueueChanged;
        running = this;
    }

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        if (intent?.Action == TranslationNotifications.ActionStop)
        {
            var mediaId = intent.GetStringExtra(TranslationNotifications.ExtraMediaId);
            var trackId = intent.GetStringExtra(TranslationNotifications.ExtraTrackId) ?? string.Empty;
            if (!string.IsNullOrEmpty(mediaId))
                queue?.Stop(new TranslationJobKey(mediaId, trackId));
            RefreshNotification();
            return StartCommandResult.NotSticky;
        }

        var notice = CurrentProgressNotice();
        var notification = notice is not null
            ? notifications!.BuildProgress(notice)
            : notifications!.BuildFallbackProgress(intent?.GetStringExtra(ExtraTitle));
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
        MainApplication.Services.Get<TranslationResultNotifier>().StopForTimeLimit();
        StopForeground(StopForegroundFlags.Remove);
        StopSelf(startId);
    }

    public override void OnTaskRemoved(Intent? rootIntent)
    {
        MainApplication.Services.Get<IAppLog>().Write("translation.service", "task_removed");
        queue?.StopAll();
        StopForeground(StopForegroundFlags.Remove);
        StopSelf();
        base.OnTaskRemoved(rootIntent);
    }

    public override void OnDestroy()
    {
        destroyed = true;
        if (ReferenceEquals(running, this))
            running = null;
        if (queue is not null)
            queue.Changed -= OnQueueChanged;
        throttle?.Dispose();
        throttle = null;
        base.OnDestroy();
    }

    private void OnQueueChanged(object? sender, TranslationChanged e)
    {
        if (destroyed)
            return;
        dispatcher?.Post(() =>
        {
            if (!destroyed)
                throttle?.Request();
        });
    }

    private void RefreshNotification()
    {
        if (destroyed || notifications is null)
            return;
        if (CurrentProgressNotice() is { } notice)
            notifications.UpdateProgress(notice);
    }

    private TranslationProgressNotice? CurrentProgressNotice()
    {
        if (queue is null || mediaItems is null)
            return null;
        return TranslationNotices.Progress(
            queue.ActiveJobs,
            job => VideoNameText.For(mediaItems.Find(job.MediaId), job.Title));
    }
}
