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
        version.SetContent("CineGloss", $"版本 {model.VersionText["CineGloss ".Length..]} · arm64");
        version.SetLeadingIcon(Resource.Drawable.ic_info, "版本");
        AddView(version);

        AddLink("源代码", "GitHub", AboutViewModel.SourceUrl);
        AddLink("开源许可", null, $"{AboutViewModel.SourceUrl}/blob/main/THIRD-PARTY-NOTICES.md");

        var logs = new ListRow(context);
        logs.SetContent("分享日志", "把最近 7 天的运行日志和崩溃记录打包成一个文件，用系统的分享发出去。日志里没有 API Key、密码、登录凭证和服务器地址。");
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

    private void AddLink(string label, string? description, string url)
    {
        var context = Context!;
        var row = new ListRow(context) { Clickable = true, Focusable = true };
        row.SetContent(label, description);
        row.Click += (_, _) =>
        {
            using var intent = new Intent(Intent.ActionView, global::Android.Net.Uri.Parse(url));
            try { context.StartActivity(intent); }
            catch (ActivityNotFoundException) { status.Show("找不到可以打开链接的应用"); }
        };
        AddRow(row);
    }

    private void AddRow(View view) => AddView(view, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
    {
        TopMargin = Dimens.Dp(Context!, Dimens.Space8)
    });
}
