using System.ComponentModel;
using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Pages.Connect;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.MediaServers;
using CineGloss.Presentation.MediaServers;

namespace CineGloss.App.Android.Pages.Settings;

internal sealed class MediaSettingsSection : LinearLayout
{
    private readonly MediaServerListViewModel model;
    private readonly Action<ServerConnectRequest> connect;
    private readonly Action<MediaServerRowItem> confirmDisconnect;

    public MediaSettingsSection(Context context, MediaServerListViewModel model,
        Action<ServerConnectRequest> connect, Action<MediaServerRowItem> confirmDisconnect) : base(context)
    {
        this.model = model;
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
        var header = new SectionHeader(Context!);
        header.SetContent("媒体服务器");
        AddView(header);

        foreach (var server in model.Rows)
            AddServer(server);
        AddRow(ControlHelpers.Text(Context!, "打开软件、从后台回到前台和在首页或媒体库下拉时，同步服务器上的变化。", TextRole.Caption));
        var add = new PillButton(Context!) { Label = "连接媒体服务器" };
        add.Click += (_, _) => connect(new ServerConnectRequest());
        AddRow(add);
    }

    private void AddServer(MediaServerRowItem server)
    {
        var context = Context!;
        var card = new LinearLayout(context)
        {
            Orientation = Orientation.Vertical,
            Background = ControlHelpers.Shape(context, Palette.Fill, Dimens.ListRadius)
        };
        var inset = Dimens.Dp(context, Dimens.Space14);
        card.SetPadding(inset, inset, inset, inset);
        card.AddView(ControlHelpers.Text(context, server.Title, TextRole.BodyStrong));
        card.AddView(ControlHelpers.Text(context, server.Info.Address, TextRole.Caption));
        card.AddView(ControlHelpers.Text(context, server.Details, TextRole.Caption));
        var status = new Banner(context);
        status.SetStatus(server.Status, server.Tone switch
        {
            StatusTone.Online => Palette.Success,
            StatusTone.Offline => Palette.Warning,
            StatusTone.Expired => Palette.Danger,
            _ => Palette.Accent
        });
        card.AddView(status);
        if (server.Info.State == ServerState.Expired)
        {
            var login = new PillButton(context) { Label = "重新登录" };
            login.Click += (_, _) => connect(new ServerConnectRequest(server.Info));
            card.AddView(login);
        }
        var libraries = new PillButton(context) { Label = "选择媒体库", Tone = ButtonTone.Secondary };
        libraries.SetButtonEnabled(server.Info.State == ServerState.Online);
        libraries.Click += (_, _) => connect(new ServerConnectRequest(server.Info, EditLibraries: true));
        card.AddView(libraries);
        var disconnect = new PillButton(context) { Label = "断开", Tone = ButtonTone.Danger };
        disconnect.Click += (_, _) => confirmDisconnect(server);
        card.AddView(disconnect);
        AddRow(card);
    }

    private void AddRow(View view) => AddView(view, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
    {
        TopMargin = Dimens.Dp(Context!, Dimens.Space12)
    });
}
