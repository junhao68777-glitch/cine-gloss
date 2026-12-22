using System.ComponentModel;
using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Pages.Connect;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Abstractions;
using CineGloss.Core.MediaServers;
using CineGloss.Presentation.MediaServers;

namespace CineGloss.App.Android.Pages.Settings;

internal sealed class MediaSettingsSection : LinearLayout
{
    private readonly MediaServerListViewModel model;
    private readonly ISettingsStore settings;
    private readonly Action<ServerConnectRequest> connect;
    private readonly Action<MediaServerRowItem> confirmDisconnect;

    public MediaSettingsSection(Context context, MediaServerListViewModel model, ISettingsStore settings,
        Action<ServerConnectRequest> connect, Action<MediaServerRowItem> confirmDisconnect) : base(context)
    {
        this.model = model;
        this.settings = settings;
        this.connect = connect;
        this.confirmDisconnect = confirmDisconnect;
        Orientation = Orientation.Vertical;
    }

    protected override void OnAttachedToWindow()
    {
        base.OnAttachedToWindow();
        model.Reload();
        model.PropertyChanged += ModelChanged;
        Render();
    }

    protected override void OnDetachedFromWindow()
    {
        model.PropertyChanged -= ModelChanged;
        base.OnDetachedFromWindow();
    }

    private void ModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(model.Rows))
            Render();
    }

    private void Render()
    {
        RemoveAllViews();
        AddView(ControlHelpers.Text(Context!, "媒体服务器", TextRole.Overline));

        foreach (var server in model.Rows)
            AddServer(server);
        AddRow(ControlHelpers.Text(Context!, "打开软件、从后台回到前台和在首页或媒体库下拉时，同步服务器上的变化。看过的进度和“已看”状态与服务器双向同步。", TextRole.FaintCaption));
        var add = new PillButton(Context!) { Label = "连接媒体服务器" };
        add.SetIcon(Resource.Drawable.ic_server);
        add.Click += (_, _) => connect(new ServerConnectRequest());
        AddView(add, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(Context!, Dimens.Space12)
        });
        AddMeteredPlaybackSetting();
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
