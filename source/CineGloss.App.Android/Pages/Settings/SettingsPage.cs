using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.LocalFiles;
using CineGloss.App.Android.Pages.Connect;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation.Queue;
using CineGloss.Infrastructure.Storage;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.MediaServers;
using CineGloss.Presentation.Settings;
using CineGloss.Presentation.Threading;

namespace CineGloss.App.Android.Pages.Settings;

internal sealed class SettingsPage : FrameLayout
{
    private readonly AppServices services;
    private readonly Action<ServerConnectRequest> connect;
    private readonly Action? addFolder;
    private readonly Action<long>? repickFolder;
    private readonly Action<string>? showToast;
    private readonly Action? exit;
    private readonly LinearLayout columns;
    private string? group;
    private bool tablet;
    private Ui.Controls.Dialog? dialog;
    private bool dialogBusy;
    private AiSettingsSection? aiSection;
    private MediaSettingsSection? mediaSection;
    // Set while the license page covers the "about" group; kept so that a layout change keeps the scroll position.
    private LicensesPage? licenses;

    public event EventHandler? BackStateChanged;
    public bool HasBackAction => dialog is not null || aiSection is not null || mediaSection is not null || licenses is not null ||
        !tablet && group is not null;

    public SettingsPage(Context context, AppServices services, bool tablet, Action<ServerConnectRequest> connect,
        string? group = null, Action? exit = null, Action? addFolder = null, Action<long>? repickFolder = null,
        Action<string>? showToast = null) : base(context)
    {
        this.services = services;
        this.connect = connect;
        this.addFolder = addFolder;
        this.repickFolder = repickFolder;
        this.showToast = showToast;
        this.group = group;
        this.tablet = tablet;
        this.exit = exit;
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
            if (!dialogBusy)
                DismissDialog();
            return true;
        }
        if (licenses is not null)
        {
            CloseLicenses();
            return true;
        }
        if (aiSection?.HandleBack() == true)
            return true;
        if (mediaSection?.HandleBack() == true)
            return true;
        if (group is null || tablet)
            return false;
        if (exit is not null)
        {
            exit();
            return true;
        }
        SelectGroup(null);
        return true;
    }

    private void SelectGroup(string? value)
    {
        group = value;
        licenses = null;
        Render();
        BackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OpenLicenses()
    {
        licenses = new LicensesPage(Context!);
        Render();
        BackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void CloseLicenses()
    {
        licenses = null;
        Render();
        BackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Render()
    {
        columns.RemoveAllViews();
        columns.Orientation = tablet ? Orientation.Horizontal : Orientation.Vertical;
        var context = Context!;
        if (tablet || group is null)
        {
            var left = NewColumn(tablet ? Dimens.Space16 : Dimens.PhonePageMargin);
            if (!tablet)
                left.SetPadding(left.PaddingLeft, Dimens.Dp(context, Dimens.PhoneSettingsHeadingOffset), left.PaddingRight, left.PaddingBottom);
            var title = ControlHelpers.Text(context, "设置", TextRole.SettingsTitle);
            if (tablet)
                title.SetPadding(Dimens.Dp(context, Dimens.Space8), 0, 0, 0);
            left.AddView(title);
            var groups = new SettingsGroup(context, Dimens.Space16);
            AddGroup(groups, "play", "播放", "双击、滑动手势、播到多少算看完", Resource.Drawable.ic_film);
            AddGroup(groups, "sub", "字幕", "字号、竖屏字幕、句子条", Resource.Drawable.ic_cc);
            AddGroup(groups, "dict", "查词", "考研和六级标记、自动暂停", Resource.Drawable.ic_book);
            AddGroup(groups, "ai", "AI 翻译", "接口和模型、只在 Wi-Fi 下翻译", Resource.Drawable.ic_spark);
            AddGroup(groups, "media", "媒体库", "文件夹和媒体服务器", Resource.Drawable.ic_folder);
            AddGroup(groups, "cache", "缓存", "翻译过的视频，删除译文", Resource.Drawable.ic_db);
            AddGroup(groups, "about", "关于", "版本和更新、开源许可、分享日志", Resource.Drawable.ic_info);
            left.AddView(groups, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
            {
                TopMargin = Dimens.Dp(context, tablet ? Dimens.Space14 : Dimens.Space18)
            });
            var width = tablet ? Dimens.Dp(context, Dimens.SettingsColumnWidth) : LayoutParams.MatchParent;
            var dividerWidth = Dimens.Dp(context, Dimens.Hairline);
            columns.AddView(Wrap(left), new LinearLayout.LayoutParams(tablet ? width - dividerWidth : width, LayoutParams.MatchParent));
            if (tablet)
                columns.AddView(new View(context) { Background = new global::Android.Graphics.Drawables.ColorDrawable(Palette.Divider) },
                    new LinearLayout.LayoutParams(dividerWidth, LayoutParams.MatchParent));
        }
        if (!tablet && group is null)
            return;

        var active = group ?? "play";
        var titleText = active switch
        {
            "play" => "播放",
            "sub" => "字幕",
            "dict" => "查词",
            "ai" => "AI 翻译",
            "media" => "媒体库",
            "cache" => "缓存",
            _ => "关于"
        };
        var right = NewColumn(Dimens.PhonePageMargin);
        var hasBack = !tablet || licenses is not null;
        var headerInset = hasBack ? Dimens.Dp(context, Dimens.Space12) : 0;
        right.SetPadding(right.PaddingLeft - headerInset, right.PaddingTop, right.PaddingRight, right.PaddingBottom);
        var header = new LinearLayout(context);
        header.SetGravity(GravityFlags.CenterVertical);
        if (hasBack)
        {
            var back = new IconButton(context);
            back.SetIcon(Resource.Drawable.ic_back, "返回");
            back.Click += (_, _) =>
            {
                if (licenses is not null)
                    CloseLicenses();
                else if (exit is not null)
                    exit();
                else
                    SelectGroup(null);
            };
            var touch = Dimens.Dp(context, Dimens.IconButtonSize);
            header.AddView(back, new LinearLayout.LayoutParams(touch, touch)
            {
                RightMargin = Dimens.Dp(context, Dimens.Space4)
            });
        }
        header.AddView(ControlHelpers.Text(context, licenses is null ? titleText : "开源许可",
            tablet ? TextRole.SettingsPaneTitle : TextRole.SettingsSubTitle));
        right.AddView(header, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = tablet ? Dimens.Dp(context, Dimens.Space4) : 0,
            BottomMargin = Dimens.Dp(context, Dimens.Space16)
        });
        var rightParameters = new LinearLayout.LayoutParams(tablet ? 0 : LayoutParams.MatchParent, LayoutParams.MatchParent, tablet ? 1 : 0);
        if (licenses is not null)
        {
            // The list scrolls by itself, so this column is not wrapped in a ScrollView.
            aiSection = null;
            mediaSection = null;
            (licenses.Parent as ViewGroup)?.RemoveView(licenses);
            right.AddView(licenses, new LinearLayout.LayoutParams(LayoutParams.MatchParent, 0, 1f) { LeftMargin = headerInset });
            columns.AddView(right, rightParameters);
            return;
        }
        aiSection = active == "ai" ? new AiSettingsSection(context, services.Get<TranslationSettingsViewModel>()) : null;
        mediaSection = active == "media" ? new MediaSettingsSection(
            context,
            services.Get<MediaServerListViewModel>(),
            services.Get<LocalFolderListViewModel>(),
            services.Get<LocalGrantStates>(),
            services.Get<ISettingsStore>(),
            services.Get<TmdbSettingsViewModel>(),
            connect,
            ShowDisconnect,
            () => addFolder?.Invoke(),
            grantId => repickFolder?.Invoke(grantId),
            ShowRemoveFolder,
            showToast) : null;
        right.AddView(active switch
            {
                "play" => new PlaybackSettingsSection(context, services.Get<ISettingsStore>()),
                "sub" => new SubtitleSettingsSection(context, services.Get<ISettingsStore>()),
                "dict" => new LookupSettingsSection(context, services.Get<ISettingsStore>()),
                "ai" => aiSection!,
                "media" => mediaSection!,
                "cache" => new CacheSection(context, services.Get<CacheSettingsViewModel>(),
                    services.Get<TranslationStatusCache>(), services.Get<TranslationQueue>(),
                    services.Get<IUiDispatcher>(), services.Get<ITimerFactory>(), ShowDeleteCache),
                _ => new AboutSection(context, services.Get<AboutViewModel>(), services.Get<ReleaseUpdateViewModel>(),
                    services.Get<AppDataPaths>().LogsDirectory, OpenLicenses)
            },
            new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent) { LeftMargin = headerInset });
        columns.AddView(Wrap(right), rightParameters);
    }

    private void AddGroup(SettingsGroup list, string key, string label, string description, int icon)
    {
        var context = Context!;
        var row = new LinearLayout(context) { Clickable = true, Focusable = true, ContentDescription = label };
        row.SetGravity(GravityFlags.CenterVertical);
        row.SetMinimumHeight(Dimens.Dp(context, Dimens.Space64));
        var vertical = Dimens.Dp(context, Dimens.Space8);
        row.SetPadding(Dimens.Dp(context, Dimens.Space14), vertical, Dimens.Dp(context, Dimens.Space12), vertical);
        row.Selected = tablet && key == (group ?? "play");
        if (row.Selected)
            row.SetBackgroundColor(Palette.FillSecondary);
        var imageBox = new FrameLayout(context) { Background = ControlHelpers.Shape(context, Palette.FillSecondary, Dimens.Space10) };
        var glyph = new ImageView(context);
        glyph.SetImageResource(icon);
        glyph.SetColorFilter(Palette.Text);
        var glyphSize = Dimens.Dp(context, Dimens.Space20);
        imageBox.AddView(glyph, new FrameLayout.LayoutParams(glyphSize, glyphSize, GravityFlags.Center));
        var iconBoxSize = Dimens.Dp(context, Dimens.SettingsGroupIconBox);
        row.AddView(imageBox, new LinearLayout.LayoutParams(iconBoxSize, iconBoxSize)
        {
            RightMargin = Dimens.Dp(context, Dimens.Space14)
        });
        var text = new LinearLayout(context) { Orientation = Orientation.Vertical };
        text.AddView(ControlHelpers.Text(context, label, TextRole.SettingsGroupName));
        if (!tablet)
            text.AddView(ControlHelpers.Text(context, description, TextRole.FaintCaption));
        row.AddView(text, new LinearLayout.LayoutParams(0, LayoutParams.WrapContent, 1));
        if (!tablet)
        {
            var arrow = new ImageView(context);
            arrow.SetImageResource(Resource.Drawable.ic_chev);
            arrow.SetColorFilter(Palette.SecondaryText);
            var size = Dimens.Dp(context, Dimens.Space18);
            row.AddView(arrow, new LinearLayout.LayoutParams(size, size) { LeftMargin = Dimens.Dp(context, Dimens.Space14) });
        }
        row.Click += (_, _) => SelectGroup(key);
        ControlHelpers.AddPressFeedback(row);
        list.AddRowView(row);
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

    private void ShowRemoveFolder(LocalFolderRow row)
    {
        if (dialog is not null)
            return;
        var context = Context!;
        dialog = new Ui.Controls.Dialog(context);
        dialog.SetContent("移除这个文件夹？",
            "影片会从媒体库里移除。观看记录和译文保留，重新添加这个文件夹后恢复。");
        var cancel = new PillButton(context) { Label = "取消", Tone = ButtonTone.Secondary };
        cancel.Click += (_, _) => DismissDialog();
        var remove = new PillButton(context) { Label = "移除", Tone = ButtonTone.Danger };
        remove.Click += (_, _) =>
        {
            services.Get<LocalMediaActions>().RemoveFolder(row.RootId);
            DismissDialog();
            showToast?.Invoke("已移除");
        };
        dialog.AddAction(cancel);
        dialog.AddAction(remove);
        AddView(dialog, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        BackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ShowDeleteCache(CacheSection section, CacheDeletePrompt prompt)
    {
        if (dialog is not null)
            return;
        var context = Context!;
        dialog = new Ui.Controls.Dialog(context);
        dialog.SetContent("删除翻译缓存？", prompt.Paragraphs[0]);
        var body = new LinearLayout(context) { Orientation = Orientation.Vertical };
        foreach (var paragraph in prompt.Paragraphs.Skip(1))
        {
            var text = ControlHelpers.Text(context, paragraph, TextRole.Body);
            text.SetTextColor(Palette.SecondaryText);
            body.AddView(text, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
            {
                TopMargin = Dimens.Dp(context, Dimens.Space10)
            });
        }
        Toggle? glossary = null;
        if (prompt.GlossaryCheckboxText is { } label)
        {
            var row = new LinearLayout(context) { Clickable = true, Focusable = true };
            row.SetGravity(GravityFlags.CenterVertical);
            row.SetMinimumHeight(Dimens.Dp(context, Dimens.Space48));
            row.AddView(ControlHelpers.Text(context, label, TextRole.Body),
                new LinearLayout.LayoutParams(0, LayoutParams.WrapContent, 1f));
            var toggle = glossary = new Toggle(context) { ContentDescription = label };
            row.AddView(toggle, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
            {
                LeftMargin = Dimens.Dp(context, Dimens.Space14)
            });
            row.Click += (_, _) => toggle.SetChecked(!toggle.IsChecked);
            body.AddView(row, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
            {
                TopMargin = Dimens.Dp(context, Dimens.Space12)
            });
        }
        dialog.SetBody(body);

        var cancel = new PillButton(context) { Label = "取消", Tone = ButtonTone.Secondary };
        cancel.Click += (_, _) => DismissDialog();
        var delete = new PillButton(context) { Label = "删除", Tone = ButtonTone.Danger };
        delete.Click += async (_, _) =>
        {
            if (dialogBusy)
                return;
            dialogBusy = true;
            delete.SetLoading(true);
            cancel.SetButtonEnabled(false);
            string? error = "删除缓存失败，请稍后再试。";
            try
            {
                error = await section.DeleteAsync(prompt, glossary?.IsChecked == true);
            }
            catch (Exception exception)
            {
                services.Get<IAppLog>().Write("cache", $"cache delete failed {exception.GetType().Name}");
            }
            dialogBusy = false;
            DismissDialog();
            showToast?.Invoke(error ?? "已删除");
        };
        dialog.AddAction(cancel);
        dialog.AddAction(delete);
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

    private LinearLayout NewColumn(float margin)
    {
        var column = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
        var padding = Dimens.Dp(Context!, margin);
        column.SetPadding(padding, 0, padding, Dimens.Dp(Context!, Dimens.PhonePageMargin));
        return column;
    }

    private ScrollView Wrap(View child)
    {
        var scroll = new ScrollView(Context!) { VerticalScrollBarEnabled = false };
        scroll.AddView(child);
        return scroll;
    }
}
