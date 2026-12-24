using Android.App;
using Android.Content;
using CineGloss.Core.Translation.Queue;
using Uri = Android.Net.Uri;

namespace CineGloss.App.Android.Translation;

internal static class TranslationLink
{
    public const string ActionOpen = "com.cinegloss.app.action.OPEN_TRANSLATION";
    public const string ExtraMediaId = "translation_link_media_id";
    public const string ExtraTrackId = "translation_link_track_id";
    private const string ExtraHandled = "translation_link_handled";

    public static PendingIntent Pending(Context context, TranslationJobKey key)
    {
        var intent = For(context, typeof(TranslationEntryActivity), key.MediaId, key.TrackId);
        var escapedMedia = Uri.Encode(key.MediaId) ?? string.Empty;
        var escapedTrack = Uri.Encode(key.TrackId) ?? string.Empty;
        intent.SetData(Uri.Parse($"cinegloss://translation/{escapedMedia}/{escapedTrack}"));
        var requestCode = HashCode.Combine(key.MediaId, key.TrackId) & 0x7FFFFFFF;
        return PendingIntent.GetActivity(
            context,
            requestCode,
            intent,
            PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }

    public static Intent For(Context context, Type activity, string mediaId, string? trackId)
    {
        var intent = new Intent(context, activity);
        intent.SetAction(ActionOpen);
        intent.PutExtra(ExtraMediaId, mediaId);
        if (!string.IsNullOrEmpty(trackId))
            intent.PutExtra(ExtraTrackId, trackId);
        intent.AddFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        return intent;
    }

    public static bool TryRead(Intent? intent, out string mediaId, out string? trackId)
    {
        mediaId = string.Empty;
        trackId = null;
        if (intent is null || intent.GetBooleanExtra(ExtraHandled, false))
            return false;

        var id = intent.GetStringExtra(ExtraMediaId);
        if (string.IsNullOrWhiteSpace(id))
            return false;

        mediaId = id;
        var tid = intent.GetStringExtra(ExtraTrackId);
        trackId = string.IsNullOrWhiteSpace(tid) ? null : tid;
        return true;
    }

    public static void MarkHandled(Intent? intent) => intent?.PutExtra(ExtraHandled, true);
}
