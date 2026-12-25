using System.ComponentModel;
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
    private readonly SettingsGroup group;
    private readonly ReleaseUpdateViewModel updates;
    private readonly SettingsRow updateRow;
    private readonly PillButton updateButton;

    public AboutSection(Context context, AboutViewModel model, ReleaseUpdateViewModel updates, string logsDirectory,
        Action openLicenses) : base(context)
    {
        this.updates = updates;
        Orientation = Orientation.Vertical;
        status = new Ui.Controls.Toast(context);
        var version = new LinearLayout(context);
        version.SetGravity(GravityFlags.CenterVertical);
        var icon = new ImageView(context)
        {
            Background = ControlHelpers.Shape(context, Palette.Fill, Dimens.Space16),
            ClipToOutline = true
        };
        icon.SetImageResource(Resource.Drawable.app_icon);
        icon.SetScaleType(ImageView.ScaleType.CenterCrop);
        var size = Dimens.Dp(context, Dimens.AboutIconSize);
        version.AddView(icon, new LinearLayout.LayoutParams(size, size)
        {
            RightMargin = Dimens.Dp(context, Dimens.Space14)
        });
        var identity = new LinearLayout(context) { Orientation = Orientation.Vertical };
        identity.AddView(ControlHelpers.Text(context, "CineGloss", TextRole.AboutName));
        identity.AddView(ControlHelpers.Text(context, $"版本 {model.VersionText["CineGloss ".Length..]} · arm64", TextRole.Meta));
        version.AddView(identity);
        AddView(version);

        group = new SettingsGroup(context);
        AddView(group, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, Dimens.Space18)
        });
        updateButton = new PillButton(context) { Compact = true };
        updateButton.Click += async (_, _) =>
        {
            if (updates.DownloadUrl is { } url)
                Open(url);
            else
                await updates.CheckAsync(CancellationToken.None);
        };
        updateRow = group.AddRow(updates.Title, updates.Description, updateButton, null);
        ShowUpdate();
        AddLink("源代码", "GitHub", AboutViewModel.SourceUrl);
        group.AddRow("开源许可", null, null, openLicenses);

        var share = new PillButton(context) { Label = "分享", Tone = ButtonTone.Secondary, Compact = true };
        share.SetIcon(Resource.Drawable.ic_share);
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
        group.AddRow("分享日志", "把最近 7 天的运行日志和崩溃记录打包成一个文件，用系统的分享发出去。日志里没有 API Key、密码、登录凭证和服务器地址。", share, null);
        var dataSource = ControlHelpers.Text(context, AboutViewModel.DataSourceText, TextRole.FaintCaption);
        AddView(dataSource, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, Dimens.Space12),
            LeftMargin = Dimens.Dp(context, Dimens.Space4),
            RightMargin = Dimens.Dp(context, Dimens.Space4)
        });
        AddView(status);
    }

    protected override void OnAttachedToWindow()
    {
        base.OnAttachedToWindow();
        updates.PropertyChanged += OnUpdateChanged;
        ShowUpdate();
    }

    protected override void OnDetachedFromWindow()
    {
        updates.PropertyChanged -= OnUpdateChanged;
        base.OnDetachedFromWindow();
    }

    private void OnUpdateChanged(object? sender, PropertyChangedEventArgs e) => ShowUpdate();

    private void ShowUpdate()
    {
        var stage = updates.Stage;
        updateRow.SetText(updates.Title, updates.Description,
            stage == ReleaseUpdateStage.Failed ? Palette.Warning : Palette.FaintText);
        var available = stage == ReleaseUpdateStage.Available;
        updateButton.Label = available ? "下载更新" : "检查";
        updateButton.Tone = available ? ButtonTone.Primary : ButtonTone.Secondary;
        updateButton.SetLoading(stage == ReleaseUpdateStage.Checking);
    }

    private void Open(string url)
    {
        if (!ExternalLinks.TryOpen(Context!, url))
            status.Show(ExternalLinks.NoAppMessage);
    }

    private void AddLink(string label, string? caption, string url)
    {
        var context = Context!;
        var trailing = caption is null ? null : ControlHelpers.Text(context, caption, TextRole.FaintCaption);
        group.AddRow(label, null, trailing, () => Open(url));
    }
}
