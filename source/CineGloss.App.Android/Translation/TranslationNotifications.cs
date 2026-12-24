using Android.App;
using Android.Content;
using Android.OS;
using AndroidX.Core.App;
using CineGloss.App.Android.Home;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Shell;

namespace CineGloss.App.Android.Translation;

internal sealed class TranslationNotifications(Context context) : ITranslationResultSink
{
    public const string ProgressChannelId = "translation_progress";
    public const string ResultChannelId = "translation_result";
    public const int ProgressNotificationId = 4101;
    public const int ResultNotificationId = 4102;
    public const string ActionStop = "com.cinegloss.app.action.STOP_TRANSLATION";
    public const string ExtraMediaId = "translation_media_id";
    public const string ExtraTrackId = "translation_track_id";

    public void EnsureChannels()
    {
        if (context.GetSystemService(Context.NotificationService) is not NotificationManager manager)
            return;

        if (manager.GetNotificationChannel(ProgressChannelId) is null)
        {
            using var progress = new NotificationChannel(ProgressChannelId, "正在翻译", NotificationImportance.Low)
            {
                Description = "翻译字幕时保持在后台运行"
            };
            progress.SetSound(null, null);
            progress.EnableVibration(false);
            progress.EnableLights(false);
            manager.CreateNotificationChannel(progress);
        }

        if (manager.GetNotificationChannel(ResultChannelId) is null)
        {
            using var result = new NotificationChannel(ResultChannelId, "翻译结果", NotificationImportance.Low)
            {
                Description = "后台翻译完成、失败或暂停时提醒"
            };
            result.SetSound(null, null);
            result.EnableVibration(false);
            result.EnableLights(false);
            manager.CreateNotificationChannel(result);
        }
    }

    public Notification BuildProgress(TranslationProgressNotice notice)
    {
        EnsureChannels();
        using var openIntent = new Intent(context, typeof(MainActivity));
        openIntent.SetFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        var contentPending = PendingIntent.GetActivity(
            context, 0, openIntent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);

        using var stopIntent = new Intent(context, typeof(TranslationForegroundService));
        stopIntent.SetAction(ActionStop);
        stopIntent.PutExtra(ExtraMediaId, notice.Key.MediaId);
        stopIntent.PutExtra(ExtraTrackId, notice.Key.TrackId);
        var stopRequestCode = HashCode.Combine(notice.Key.MediaId, notice.Key.TrackId) & 0x7FFFFFFF;
        var stopPending = PendingIntent.GetService(
            context, stopRequestCode, stopIntent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);

        using var builder = new NotificationCompat.Builder(context, ProgressChannelId);
        builder.SetSmallIcon(Resource.Drawable.ic_spark)!
            .SetContentTitle(notice.Title)!
            .SetContentText(notice.Text)!
            .SetProgress(100, notice.Percent, false)!
            .SetOngoing(true)!
            .SetSilent(true)!
            .SetOnlyAlertOnce(true)!
            .SetForegroundServiceBehavior(NotificationCompat.ForegroundServiceImmediate)!
            .SetContentIntent(contentPending)!
            .AddAction(0, "停止翻译", stopPending);

        if (!string.IsNullOrEmpty(notice.QueueText))
            builder.SetSubText(notice.QueueText);

        return builder.Build()!;
    }

    public Notification BuildFallbackProgress(string? title)
    {
        EnsureChannels();
        using var openIntent = new Intent(context, typeof(MainActivity));
        openIntent.SetFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        var contentPending = PendingIntent.GetActivity(
            context, 0, openIntent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);

        using var builder = new NotificationCompat.Builder(context, ProgressChannelId);
        builder.SetSmallIcon(Resource.Drawable.ic_spark)!
            .SetContentTitle("CineGloss · 正在翻译")!
            .SetContentText(string.IsNullOrWhiteSpace(title) ? "准备中 · 0%" : $"{title} · 0%")!
            .SetProgress(100, 0, false)!
            .SetOngoing(true)!
            .SetSilent(true)!
            .SetOnlyAlertOnce(true)!
            .SetForegroundServiceBehavior(NotificationCompat.ForegroundServiceImmediate)!
            .SetContentIntent(contentPending);
        return builder.Build()!;
    }

    public void UpdateProgress(TranslationProgressNotice notice)
    {
        if (context.GetSystemService(Context.NotificationService) is not NotificationManager manager)
            return;
        try
        {
            manager.Notify(ProgressNotificationId, BuildProgress(notice));
        }
        catch
        {
            // Ignore notification errors when permission is denied or process is tearing down.
        }
    }

    public void Show(TranslationResultNotice notice)
    {
        EnsureChannels();
        if (context.GetSystemService(Context.NotificationService) is not NotificationManager manager)
            return;

        using var openIntent = new Intent(context, typeof(MainActivity));
        openIntent.SetFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        var contentPending = PendingIntent.GetActivity(
            context, 0, openIntent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);

        using var builder = new NotificationCompat.Builder(context, ResultChannelId);
        builder.SetSmallIcon(Resource.Drawable.ic_spark)!
            .SetContentTitle(notice.Title)!
            .SetContentText(notice.VideoName)!
            .SetAutoCancel(true)!
            .SetSilent(true)!
            .SetContentIntent(contentPending);

        if (!string.IsNullOrEmpty(notice.Detail))
        {
            var style = new NotificationCompat.BigTextStyle()
                .BigText($"{notice.VideoName}\n{notice.Detail}");
            builder.SetStyle(style);
        }

        try
        {
            manager.Notify(TagFor(notice.Key), ResultNotificationId, builder.Build()!);
        }
        catch
        {
            // Ignore notification errors when permission is denied.
        }
    }

    public void Cancel(TranslationJobKey key)
    {
        if (context.GetSystemService(Context.NotificationService) is not NotificationManager manager)
            return;
        try
        {
            manager.Cancel(TagFor(key), ResultNotificationId);
        }
        catch
        {
            // Ignore cancellation errors.
        }
    }

    private static string TagFor(TranslationJobKey key) => $"{key.MediaId}|{key.TrackId}";
}
