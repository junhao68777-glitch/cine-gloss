using System.ComponentModel;
using Android.Content;
using Android.Text;
using Android.Text.Style;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.LocalFiles;
using CineGloss.App.Android.Pages.Connect;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Abstractions;
using CineGloss.Core.MediaServers;
using CineGloss.Presentation.MediaServers;
using CineGloss.Presentation.Settings;

namespace CineGloss.App.Android.Pages.Settings;

internal sealed class MediaSettingsSection : LinearLayout
{
    private readonly MediaServerListViewModel model;
    private readonly LocalFolderListViewModel folders;
    private readonly LocalGrantStates grantStates;
    private readonly ISettingsStore settings;
    private readonly TmdbSettingsViewModel tmdb;
    private readonly InputDialog inputDialog;
    private readonly CancellationTokenSource lifetime = new();
    private readonly Action<ServerConnectRequest> connect;
    private readonly Action<MediaServerRowItem> confirmDisconnect;
    private readonly Action addFolder;
    private readonly Action<long> repickFolder;
    private readonly Action<LocalFolderRow> confirmRemoveFolder;
    private readonly Action<string>? showToast;

    public MediaSettingsSection(Context context, MediaServerListViewModel model, LocalFolderListViewModel folders,
        LocalGrantStates grantStates, ISettingsStore settings, TmdbSettingsViewModel tmdb,
        Action<ServerConnectRequest> connect, Action<MediaServerRowItem> confirmDisconnect,
        Action addFolder, Action<long> repickFolder, Action<LocalFolderRow> confirmRemoveFolder,
        Action<string>? showToast = null) : base(context)
    {
        this.model = model;
        this.folders = folders;
        this.grantStates = grantStates;
        this.settings = settings;
        this.tmdb = tmdb;
        this.connect = connect;
        this.confirmDisconnect = confirmDisconnect;
        this.addFolder = addFolder;
        this.repickFolder = repickFolder;
        this.confirmRemoveFolder = confirmRemoveFolder;
        this.showToast = showToast;
        inputDialog = new InputDialog(context);
        Orientation = Orientation.Vertical;
    }

    public bool HandleBack()
    {
        if (!inputDialog.IsShowing)
            return false;
        inputDialog.Dismiss();
        return true;
    }

    protected override void OnAttachedToWindow()
    {
        base.OnAttachedToWindow();
        model.Reload();
        folders.Reload();
        model.PropertyChanged += ModelChanged;
        folders.PropertyChanged += FoldersChanged;
        tmdb.PropertyChanged += TmdbChanged;
        grantStates.Changed += GrantStatesChanged;
        Render();
    }

    protected override void OnDetachedFromWindow()
    {
        inputDialog.Dismiss();
        lifetime.Cancel();
        model.PropertyChanged -= ModelChanged;
        folders.PropertyChanged -= FoldersChanged;
        tmdb.PropertyChanged -= TmdbChanged;
        grantStates.Changed -= GrantStatesChanged;
        base.OnDetachedFromWindow();
    }

    private void TmdbChanged(object? sender, PropertyChangedEventArgs e) => Post(() =>
    {
        if (IsAttachedToWindow)
            Render();
    });

    private void ModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(model.Rows))
            Render();
    }

    private void FoldersChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(folders.Rows))
            Render();
    }

    private void GrantStatesChanged(object? sender, EventArgs e)
    {
        folders.Reload();
        Render();
    }

    private void Render()
    {
        RemoveAllViews();
        AddFoldersSection();
        var serverHeader = ControlHelpers.Text(Context!, "媒体服务器", TextRole.Overline);
        AddView(serverHeader, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(Context!, Dimens.Space18)
        });

        foreach (var server in model.Rows)
            AddServer(server);
        AddRow(ControlHelpers.Text(Context!, "打开软件、从后台回到前台和在首页或媒体库下拉时，扫描文件夹并同步服务器上的变化；看过的进度和“已看”状态与服务器双向同步。", TextRole.FaintCaption));
        var add = new PillButton(Context!) { Label = "连接媒体服务器" };
        add.SetIcon(Resource.Drawable.ic_server);
        add.Click += (_, _) => connect(new ServerConnectRequest());
        AddView(add, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(Context!, Dimens.Space12)
        });
        AddMeteredPlaybackSetting();
        AddTmdbSection();
    }

    private void AddFoldersSection()
    {
        var context = Context!;
        AddView(ControlHelpers.Text(context, "文件夹", TextRole.Overline));
        var group = new SettingsGroup(context);

        foreach (var folder in folders.Rows)
        {
            var row = folder;
            var actions = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            actions.SetGravity(GravityFlags.CenterVertical);
            if (row.IsUnavailable)
            {
                var repick = new PillButton(context) { Label = "重新选择", Tone = ButtonTone.Primary, Compact = true };
                repick.Click += (_, _) => repickFolder(row.GrantId);
                actions.AddView(repick, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
                {
                    RightMargin = Dimens.Dp(context, Dimens.Space8)
                });
            }
            var remove = new PillButton(context) { Label = "移除", Tone = ButtonTone.Secondary, Compact = true };
            remove.Click += (_, _) => confirmRemoveFolder(row);
            actions.AddView(remove);

            var rowView = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            rowView.SetGravity(GravityFlags.CenterVertical);
            rowView.SetMinimumHeight(Dimens.Dp(context, 56));
            rowView.SetPadding(Dimens.Dp(context, 16), Dimens.Dp(context, 10), Dimens.Dp(context, 16), Dimens.Dp(context, 10));

            var textCol = new LinearLayout(context) { Orientation = Orientation.Vertical };
            var name = ControlHelpers.Text(context, row.Name, TextRole.Body);
            name.SetTextColor(Palette.Text);
            textCol.AddView(name);

            var detail = ControlHelpers.Text(context, row.Detail, TextRole.FaintCaption);
            if (row.IsUnavailable && row.Detail.EndsWith("无法访问", StringComparison.Ordinal))
            {
                var span = new SpannableString(row.Detail);
                var start = row.Detail.Length - "无法访问".Length;
                span.SetSpan(new ForegroundColorSpan(Palette.Danger), start, row.Detail.Length, SpanTypes.ExclusiveExclusive);
                detail.SetText(span, TextView.BufferType.Spannable);
            }
            textCol.AddView(detail, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
            {
                TopMargin = Dimens.Dp(context, 2)
            });

            rowView.AddView(textCol, new LinearLayout.LayoutParams(0, LayoutParams.WrapContent, 1f)
            {
                RightMargin = Dimens.Dp(context, 12)
            });
            rowView.AddView(actions, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent));
            group.AddRowView(rowView);
        }

        var addRow = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        addRow.SetGravity(GravityFlags.CenterVertical);
        addRow.SetMinimumHeight(Dimens.Dp(context, 56));
        addRow.SetPadding(Dimens.Dp(context, 16), Dimens.Dp(context, 10), Dimens.Dp(context, 16), Dimens.Dp(context, 10));
        var hint = ControlHelpers.Text(context, "添加文件夹后马上扫描", TextRole.Body);
        hint.SetTextColor(Palette.SecondaryText);
        addRow.AddView(hint, new LinearLayout.LayoutParams(0, LayoutParams.WrapContent, 1f)
        {
            RightMargin = Dimens.Dp(context, 12)
        });
        var addButton = new PillButton(context) { Label = "添加文件夹", Tone = ButtonTone.Secondary, Compact = true };
        addButton.Click += (_, _) => addFolder();
        addRow.AddView(addButton);
        group.AddRowView(addRow);

        AddRow(group);
    }

    private void AddMeteredPlaybackSetting()
    {
        var group = new SettingsGroup(Context!);
        string CurrentValue() => settings.Current.MediaServer.AskBeforeMeteredPlayback ? "每次询问" : "直接播放";
        var value = ControlHelpers.Text(Context!, CurrentValue(), TextRole.Meta);
        group.AddRow("用移动数据播放服务器影片", "原始文件很大，一集可能有几 GB", value, () =>
        {
            settings.Update(current => current with
            {
                MediaServer = current.MediaServer with
                {
                    AskBeforeMeteredPlayback = !current.MediaServer.AskBeforeMeteredPlayback
                }
            });
            value.Text = CurrentValue();
        });
        AddRow(group);
    }

    private void AddTmdbSection()
    {
        var context = Context!;
        var header = ControlHelpers.Text(context, "影视资料", TextRole.Overline);
        AddView(header, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, Dimens.Space18)
        });

        var group = new SettingsGroup(context);
        const string note = "申请方法：在 TMDB 官网注册账号 → 账户设置 → API → 申请个人用途的 Key（免费）→ 复制到这里。v3 API Key 或 v4 读访问令牌都可以。加密保存在这台设备上。";

        void OpenKeyDialog() => inputDialog.Show(
            "TMDB API Key",
            string.Empty,
            "输入 TMDB Key 或令牌",
            InputKind.Secret,
            save: key =>
            {
                if (!string.IsNullOrWhiteSpace(key))
                {
                    tmdb.SaveKey(key);
                    showToast?.Invoke("已保存");
                }
            },
            clear: tmdb.HasKey ? () =>
            {
                tmdb.ClearKey();
                showToast?.Invoke("已清除");
            } : null,
            note: note);

        if (tmdb.HasKey)
        {
            group.AddValueArrowRow(
                "TMDB API Key",
                "用来获取海报、简介和演员；不填时用文件名和视频截帧",
                "已配置",
                OpenKeyDialog,
                Palette.Success);
        }
        else
        {
            var fillBtn = new PillButton(context) { Label = "填写", Tone = ButtonTone.Accent, Compact = true };
            fillBtn.Click += (_, _) => OpenKeyDialog();
            group.AddRow("TMDB API Key", "用来获取海报、简介和演员；不填时用文件名和视频截帧", fillBtn, OpenKeyDialog);
        }

        var testBtn = new PillButton(context) { Label = "测试", Tone = ButtonTone.Secondary, Compact = true };
        testBtn.SetLoading(tmdb.TestState == TmdbTestState.Testing);
        testBtn.SetButtonEnabled(tmdb.HasKey && tmdb.TestState != TmdbTestState.Testing);
        testBtn.Click += async (_, _) =>
        {
            try
            {
                await tmdb.TestAsync(lifetime.Token);
            }
            catch (OperationCanceledException)
            {
            }
        };

        var testRow = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        testRow.SetGravity(GravityFlags.CenterVertical);
        testRow.SetMinimumHeight(Dimens.Dp(context, 56));
        testRow.SetPadding(Dimens.Dp(context, 16), Dimens.Dp(context, 10), Dimens.Dp(context, 16), Dimens.Dp(context, 10));

        var testCol = new LinearLayout(context) { Orientation = Orientation.Vertical };
        var testTitle = ControlHelpers.Text(context, "测试连接", TextRole.Body);
        testTitle.SetTextColor(Palette.Text);
        testCol.AddView(testTitle);

        var testDesc = ControlHelpers.Text(context, tmdb.TestText, TextRole.FaintCaption);
        if (tmdb.TestState == TmdbTestState.Ready)
            testDesc.SetTextColor(Palette.Success);
        else if (tmdb.TestState == TmdbTestState.Failed)
            testDesc.SetTextColor(Palette.Warning);
        testCol.AddView(testDesc, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, 2)
        });

        testRow.AddView(testCol, new LinearLayout.LayoutParams(0, LayoutParams.WrapContent, 1f)
        {
            RightMargin = Dimens.Dp(context, 12)
        });
        testRow.AddView(testBtn, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent));
        group.AddRowView(testRow);

        AddRow(group);
        var credit = ControlHelpers.Text(context, "影视资料来自 TMDB；本产品与 TMDB 无隶属关系", TextRole.FaintCaption);
        AddView(credit, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, Dimens.Space8),
            LeftMargin = Dimens.Dp(context, Dimens.Space4),
            RightMargin = Dimens.Dp(context, Dimens.Space4)
        });
    }

    private void AddServer(MediaServerRowItem server)
    {
        var context = Context!;
        var card = new LinearLayout(context)
        {
            Orientation = Orientation.Vertical,
            Background = ControlHelpers.Shape(context, Palette.Fill, Dimens.ListRadius)
        };
        var horizontal = Dimens.Dp(context, Dimens.Space16);
        var vertical = Dimens.Dp(context, Dimens.Space14);
        card.SetPadding(horizontal, vertical, horizontal, vertical);
        var heading = new LinearLayout(context);
        heading.SetGravity(GravityFlags.CenterVertical);
        var icon = new ImageView(context);
        icon.SetImageResource(Resource.Drawable.ic_server);
        icon.SetColorFilter(Palette.Text);
        var iconSize = Dimens.Dp(context, Dimens.Space18);
        heading.AddView(icon, new LinearLayout.LayoutParams(iconSize, iconSize)
        {
            RightMargin = Dimens.Dp(context, Dimens.Space8)
        });
        heading.AddView(ControlHelpers.Text(context, server.Title, TextRole.ServerName));
        card.AddView(heading);
        var address = ControlHelpers.Text(context, server.Info.Address, TextRole.FaintCaption);
        address.Typeface = global::Android.Graphics.Typeface.Monospace;
        address.SetSingleLine();
        address.Ellipsize = global::Android.Text.TextUtils.TruncateAt.End;
        card.AddView(address, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, Dimens.Space4),
            BottomMargin = Dimens.Dp(context, Dimens.Space2)
        });
        card.AddView(ControlHelpers.Text(context, server.Details, TextRole.ServerStatus));
        var status = new DotLabel(context, server.Status, server.Tone switch
        {
            StatusTone.Online => Palette.Success,
            StatusTone.Offline => Palette.Warning,
            StatusTone.Expired => Palette.Danger,
            _ => Palette.Accent
        }, TextRole.ServerStatus);
        card.AddView(status);

        var buttons = new WrappingRow(context, Dimens.Space10);
        if (server.Info.State == ServerState.Expired)
        {
            var login = new PillButton(context) { Label = "重新登录", Compact = true };
            login.Click += (_, _) => connect(new ServerConnectRequest(server.Info));
            buttons.AddView(login);
        }
        var libraries = new PillButton(context) { Label = "选择媒体库", Tone = ButtonTone.Secondary, Compact = true };
        libraries.SetButtonEnabled(server.Info.State == ServerState.Online);
        libraries.Click += (_, _) => connect(new ServerConnectRequest(server.Info, EditLibraries: true));
        buttons.AddView(libraries);
        var disconnect = new PillButton(context) { Label = "断开", Tone = ButtonTone.Danger, Compact = true };
        disconnect.Click += (_, _) => confirmDisconnect(server);
        buttons.AddView(disconnect);
        card.AddView(buttons, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, Dimens.Space10)
        });
        AddRow(card);
    }

    private void AddRow(View view) => AddView(view, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
    {
        TopMargin = Dimens.Dp(Context!, Dimens.Space12)
    });
}
