using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Diagnostics;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Settings;

namespace CineGloss.App.Android.Pages.Settings;

internal sealed class AboutSection : LinearLayout
{
    private readonly Ui.Controls.Toast status;

    public AboutSection(Context context, AboutViewModel model, string logsDirectory) : base(context)
    {
        Orientation = Orientation.Vertical;
        status = new Ui.Controls.Toast(context);
        var version = new ListRow(context);
        version.SetContent("CineGloss", $"版本 {model.VersionText} · arm64");
        version.SetLeadingIcon(Resource.Drawable.ic_info, "版本");
        AddView(version);

        var source = new ListRow(context) { Clickable = true, Focusable = true };
        source.SetContent("源代码", "GitHub");
        source.Click += (_, _) =>
        {
            using var intent = new Intent(Intent.ActionView, global::Android.Net.Uri.Parse(AboutViewModel.SourceUrl));
            try { context.StartActivity(intent); }
            catch (ActivityNotFoundException) { status.Show("找不到可以打开链接的应用"); }
        };
        AddRow(source);

        var logs = new ListRow(context);
        logs.SetContent("分享日志", "把最近 7 天的运行日志和崩溃记录打包成一个文件，用系统的分享发出去。");
        var share = new PillButton(context) { Label = "分享", Tone = ButtonTone.Secondary };
        share.Click += (_, _) =>
        {
            try
            {
                using var intent = LogSharing.CreateShareIntent(context, logsDirectory);
                context.StartActivity(intent);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ActivityNotFoundException)
            {
                status.Show("无法分享日志");
            }
        };
        logs.SetTrailing(share);
        AddRow(logs);
        AddRow(status);
    }

    private void AddRow(View view) => AddView(view, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
    {
        TopMargin = Dimens.Dp(Context!, Dimens.Space8)
    });
}
