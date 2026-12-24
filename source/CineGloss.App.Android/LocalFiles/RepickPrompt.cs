using Android.App;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Presentation.Text;

namespace CineGloss.App.Android.LocalFiles;

internal static class RepickPrompt
{
    public static void Show(
        Activity activity,
        string path,
        IMediaItemRepository mediaItems,
        IWatchHistoryRepository history,
        Action onPickFile)
    {
        if (activity.IsFinishing || activity.IsDestroyed)
            return;

        var overlay = new Ui.Controls.Dialog(activity);
        overlay.SetContent(
            "需要重新选择这个文件",
            "安卓只允许临时读取从其他应用打开的文件。重新选择同一个文件后，从上次的位置继续，以后不用再选。");

        var fileName = Path.GetFileName(LocalFilePath.DisplayPath(path));
        var item = mediaItems.FindByPath(path);
        var record = item is null ? null : history.Find(item.Id);
        var summary = record is { Position.Ticks: > 0 }
            ? $"{fileName} · 看到 {TimeText.Format(record.Position)}"
            : fileName;

        var box = new TextView(activity)
        {
            Text = summary,
            Background = ControlHelpers.Shape(activity, Palette.Fill, 16)
        };
        TextStyles.Apply(box, TextRole.Body);
        box.SetTextColor(Palette.Text);
        box.SetPadding(Dimens.Dp(activity, 14), Dimens.Dp(activity, 10), Dimens.Dp(activity, 14), Dimens.Dp(activity, 10));
        overlay.AddBodyView(box, 10);

        var window = new global::Android.App.Dialog(activity);
        window.RequestWindowFeature((int)global::Android.Views.WindowFeatures.NoTitle);
        window.SetContentView(overlay);
        window.Window?.SetBackgroundDrawableResource(global::Android.Resource.Color.Transparent);

        var cancel = new PillButton(activity) { Label = "取消", Tone = ButtonTone.Secondary };
        cancel.Click += (_, _) => window.Dismiss();
        overlay.AddAction(cancel);

        var pick = new PillButton(activity) { Label = "选择文件", Tone = ButtonTone.Accent };
        pick.Click += (_, _) =>
        {
            window.Dismiss();
            onPickFile();
        };
        overlay.AddAction(pick);

        window.Show();
        window.Window?.SetLayout(-1, -1);
    }
}
