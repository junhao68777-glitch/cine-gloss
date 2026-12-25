using Android.Content;

namespace CineGloss.App.Android;

internal static class ExternalLinks
{
    public const string NoAppMessage = "找不到可以打开链接的应用";

    /// <returns>False when nothing on the device can open the address.</returns>
    public static bool TryOpen(Context context, string url)
    {
        using var intent = new Intent(Intent.ActionView, global::Android.Net.Uri.Parse(url));
        try
        {
            context.StartActivity(intent);
            return true;
        }
        catch (ActivityNotFoundException)
        {
            return false;
        }
    }
}
