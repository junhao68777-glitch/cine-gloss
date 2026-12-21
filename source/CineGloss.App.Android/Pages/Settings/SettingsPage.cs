using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Pages.Connect;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Infrastructure.Storage;
using CineGloss.Presentation.MediaServers;
using CineGloss.Presentation.Settings;

namespace CineGloss.App.Android.Pages.Settings;

internal sealed class SettingsPage : FrameLayout
{
    private readonly AppServices services;
    private readonly Action<ServerConnectRequest> connect;
    private readonly LinearLayout columns;
    private string? group;
    private bool tablet;
    private Ui.Controls.Dialog? dialog;

    public event EventHandler? BackStateChanged;
    public bool HasBackAction => dialog is not null || !tablet && group is not null;

    public SettingsPage(Context context, AppServices services, bool tablet, Action<ServerConnectRequest> connect,
        string? group = null) : base(context)
    {
        this.services = services;
        this.connect = connect;
        this.group = group;
        this.tablet = tablet;
        columns = new LinearLayout(context);
        AddView(columns, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        Render();
    }

    public void SetTabletLayout(bool value)
    {
        if (tablet == value)
            return;
        tablet = value;
        Render();
        BackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool HandleBack()
    {
        if (dialog is not null)
        {
            DismissDialog();
            return true;
        }
        if (group is null || tablet)
            return false;
        SelectGroup(null);
        return true;
    }

    private void SelectGroup(string? value)
    {
        group = value;
        Render();
        BackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Render()
    {
        columns.RemoveAllViews();
        columns.Orientation = tablet ? Orientation.Horizontal : Orientation.Vertical;
        var left = NewColumn();
        if (tablet || group is null)
        {
            left.AddView(ControlHelpers.Text(Context!, "设置", TextRole.PageTitle));
            AddGroup(left, "media", "媒体库", "文件夹和媒体服务器", Resource.Drawable.ic_folder);
            AddGroup(left, "about", "关于", "版本、开源许可、分享日志", Resource.Drawable.ic_info);
            var width = tablet ? Dimens.Dp(Context!, Dimens.SettingsColumnWidth) : LayoutParams.MatchParent;
            columns.AddView(Wrap(left), new LinearLayout.LayoutParams(width, LayoutParams.MatchParent));
        }
        if (!tablet && group is null)
            return;

        var active = group ?? "media";
        var right = NewColumn();
        var header = new LinearLayout(Context!) { Orientation = Orientation.Horizontal };
        header.SetGravity(GravityFlags.CenterVertical);
        if (!tablet)
        {
            var back = new IconButton(Context!);
            back.SetIcon(Resource.Drawable.ic_back, "返回");
            back.Click += (_, _) => SelectGroup(null);
            header.AddView(back);
        }
        header.AddView(ControlHelpers.Text(Context!, active == "media" ? "媒体库" : "关于", TextRole.SectionTitle));
        right.AddView(header);
        right.AddView(active == "media"
            ? new MediaSettingsSection(Context!, services.Get<MediaServerListViewModel>(), connect, ShowDisconnect)
            : new AboutSection(Context!, services.Get<AboutViewModel>(), services.Get<AppDataPaths>().LogsDirectory));
        columns.AddView(Wrap(right), new LinearLayout.LayoutParams(tablet ? 0 : LayoutParams.MatchParent, LayoutParams.MatchParent, tablet ? 1 : 0));
    }

    private void AddGroup(LinearLayout list, string key, string label, string description, int icon)
    {
        var row = new ListRow(Context!) { Clickable = true, Focusable = true };
        row.SetLeadingIcon(icon, label);
        row.SetContent(label, tablet ? null : description);
        row.Selected = tablet && key == (group ?? "media");
        if (row.Selected)
            row.Background = ControlHelpers.Shape(Context!, Palette.FillSelected, Dimens.ListRadius);
        if (!tablet)
        {
            var arrow = new ImageView(Context!);
            arrow.SetImageResource(Resource.Drawable.ic_chev);
            arrow.SetColorFilter(Palette.SecondaryText);
            row.SetTrailing(arrow);
        }
        row.Click += (_, _) => SelectGroup(key);
        list.AddView(row, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(Context!, Dimens.Space8)
        });
    }

    private void ShowDisconnect(MediaServerRowItem row)
    {
        if (dialog is not null)
            return;
        var context = Context!;
        dialog = new Ui.Controls.Dialog(context);
        dialog.SetContent($"断开“{row.Info.Name}”？",
            $"这台服务器上的 {row.Info.ItemCount} 部影片会从媒体库和最近观看里移除。翻译缓存保留，以后重新连接这台服务器时接着用。");
        var cancel = new PillButton(context) { Label = "取消", Tone = ButtonTone.Secondary };
        cancel.Click += (_, _) => DismissDialog();
        var disconnect = new PillButton(context) { Label = "断开", Tone = ButtonTone.Danger };
        disconnect.Click += async (_, _) =>
        {
            disconnect.SetLoading(true);
            cancel.SetButtonEnabled(false);
            try { await services.Get<MediaServerListViewModel>().DisconnectAsync(row, CancellationToken.None); }
            finally { DismissDialog(); }
        };
        dialog.AddAction(cancel);
        dialog.AddAction(disconnect);
        AddView(dialog, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        BackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void DismissDialog()
    {
        if (dialog is null)
            return;
        RemoveView(dialog);
        dialog = null;
        BackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private LinearLayout NewColumn()
    {
        var column = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
        var padding = Dimens.Dp(Context!, Dimens.PhonePageMargin);
        column.SetPadding(padding, Dimens.Dp(Context!, Dimens.Space16), padding, padding);
        return column;
    }

    private ScrollView Wrap(View child)
    {
        var scroll = new ScrollView(Context!);
        scroll.AddView(child);
        return scroll;
    }
}
