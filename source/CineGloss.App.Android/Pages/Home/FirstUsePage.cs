using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;

namespace CineGloss.App.Android.Pages.Home;

internal sealed class FirstUsePage : LinearLayout
{
    public FirstUsePage(Context context, Action connect) : base(context)
    {
        Orientation = Orientation.Vertical;
        SetGravity(GravityFlags.Center);
        var empty = new EmptyState(context);
        empty.SetContent("连接媒体服务器", "浏览 Jellyfin 或 Emby 服务器上的电影和剧集，播放进度和服务器同步。");
        var button = new PillButton(context) { Label = "连接媒体服务器" };
        button.Click += (_, _) => connect();
        empty.AddAction(button);
        AddView(empty, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
    }
}
