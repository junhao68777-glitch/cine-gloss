using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using AndroidX.Core.Content;

namespace CineGloss.App.Android.Translation;

internal static class NotificationPermission
{
    public const int RequestCode = 4301;
    private const string PrefsName = "cinegloss_notifications";
    private const string AskedKey = "asked_post_notifications";

    public static void RequestOnce(Activity activity)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(33))
            return;
        if (ContextCompat.CheckSelfPermission(activity, Manifest.Permission.PostNotifications) == Permission.Granted)
            return;

        var prefs = activity.GetSharedPreferences(PrefsName, FileCreationMode.Private);
        if (prefs is null || prefs.GetBoolean(AskedKey, false))
            return;

        prefs.Edit()?.PutBoolean(AskedKey, true)?.Apply();
        activity.RequestPermissions([Manifest.Permission.PostNotifications], RequestCode);
    }

    public static void OnResult(Context context, int requestCode, string[] permissions, Permission[] grantResults)
    {
        if (requestCode != RequestCode)
            return;
        for (var i = 0; i < permissions.Length && i < grantResults.Length; i++)
        {
            if (permissions[i] == Manifest.Permission.PostNotifications && grantResults[i] == Permission.Granted)
            {
                TranslationForegroundService.RefreshIfRunning();
                break;
            }
        }
    }

    public static void Reset(Context context)
    {
        var prefs = context.GetSharedPreferences(PrefsName, FileCreationMode.Private);
        prefs?.Edit()?.Remove(AskedKey)?.Apply();
    }
}
