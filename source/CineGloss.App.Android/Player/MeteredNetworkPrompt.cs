using System.Globalization;
using Android.App;
using Android.Content;
using Android.Net;
using Android.Views;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.Core.Abstractions;

namespace CineGloss.App.Android.Player;

internal static class MeteredNetworkPrompt
{
    public static async Task<bool> ConfirmAsync(Activity activity, ISettingsStore settings, long bytes)
    {
        if (!settings.Current.MediaServer.AskBeforeMeteredPlayback || !IsOnCellular(activity))
            return true;

        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var content = new Ui.Controls.Dialog(activity);
        content.SetContent(string.Empty, Message(bytes));
        var remember = content.AddCheckBox("不再询问");
        using var dialog = new global::Android.App.Dialog(activity);
        dialog.RequestWindowFeature((int)WindowFeatures.NoTitle);
        dialog.SetContentView(content);
        dialog.Window?.SetBackgroundDrawableResource(global::Android.Resource.Color.Transparent);
        dialog.DismissEvent += (_, _) => answer.TrySetResult(false);

        var cancel = new PillButton(activity) { Label = "取消", Tone = ButtonTone.Secondary };
        cancel.Click += (_, _) => dialog.Dismiss();
        content.AddAction(cancel);
        var play = new PillButton(activity) { Label = "播放" };
        play.Click += (_, _) =>
        {
            if (remember.Checked)
                settings.Update(value => value with
                {
                    MediaServer = value.MediaServer with { AskBeforeMeteredPlayback = false }
                });
            answer.TrySetResult(true);
            dialog.Dismiss();
        };
        content.AddAction(play);
        dialog.Show();
        dialog.Window?.SetLayout(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent);
        return await answer.Task;
    }

    private static bool IsOnCellular(Context context)
    {
        var connectivity = (ConnectivityManager?)context.GetSystemService(Context.ConnectivityService);
        if (connectivity?.ActiveNetwork is not { } active || connectivity.GetNetworkCapabilities(active) is not { } capabilities)
            return false;

        return capabilities.HasTransport(TransportType.Cellular)
            && !capabilities.HasTransport(TransportType.Wifi)
            && !capabilities.HasTransport(TransportType.Ethernet);
    }

    private static string Message(long bytes)
    {
        if (bytes <= 0)
            return "正在使用移动数据。";

        var size = bytes >= 1_000_000_000
            ? (bytes / 1e9).ToString("0.0", CultureInfo.InvariantCulture) + " GB"
            : Math.Max(1, Math.Round(bytes / 1e6)).ToString("0", CultureInfo.InvariantCulture) + " MB";
        return $"正在使用移动数据，这个文件约 {size}。";
    }
}
