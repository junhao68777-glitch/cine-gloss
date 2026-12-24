using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Pages.Home;

internal sealed class FirstUsePage : FrameLayout
{
    public FirstUsePage(Context context, Action connect, Action addFolder, Action openFile) : base(context)
    {
        var container = new LinearLayout(context) { Orientation = Orientation.Vertical };
        var margin = Dimens.Dp(context, Dimens.PhonePageMargin);
        SetPadding(margin, Dimens.Dp(context, 44), margin, Dimens.Dp(context, 20));

        var title = ControlHelpers.Text(context, "先添加视频", TextRole.PageTitle);
        TextStyles.ApplyFont(title, 28, 700);
        container.AddView(title, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            BottomMargin = Dimens.Dp(context, 6)
        });

        var subtitle = ControlHelpers.Text(context, "三种方式可以一起用，之后在设置里增减。", TextRole.Body);
        subtitle.SetTextColor(Palette.SecondaryText);
        subtitle.SetLineSpacing(0, 1.4f);
        container.AddView(subtitle, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            BottomMargin = Dimens.Dp(context, 22)
        });

        container.AddView(MakeCard(context, Resource.Drawable.ic_server, "连接媒体服务器",
            "浏览 Jellyfin 或 Emby 上的电影和剧集，播放进度和服务器同步", connect));
        container.AddView(MakeCard(context, Resource.Drawable.ic_folder, "添加文件夹",
            "扫描这台设备上的视频，生成海报墙", addFolder));
        container.AddView(MakeCard(context, Resource.Drawable.ic_file, "打开文件",
            "直接播放一个视频，不加入媒体库", openFile));

        var maxWidth = Math.Min(
            context.Resources?.DisplayMetrics?.WidthPixels ?? Dimens.Dp(context, 560),
            Dimens.Dp(context, 560));
        AddView(container, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent, GravityFlags.CenterHorizontal));
        container.LayoutParameters = new LayoutParams(
            Math.Min(maxWidth, LayoutParams.MatchParent == -1 ? maxWidth : maxWidth),
            LayoutParams.WrapContent,
            GravityFlags.CenterHorizontal);
    }

    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        var available = MeasureSpec.GetSize(widthMeasureSpec) - PaddingLeft - PaddingRight;
        var cap = Dimens.Dp(Context!, 560);
        if (ChildCount > 0 && GetChildAt(0) is { } child && available > 0)
            child.LayoutParameters!.Width = Math.Min(available, cap);
        base.OnMeasure(widthMeasureSpec, heightMeasureSpec);
    }

    private static View MakeCard(Context context, int iconRes, string heading, string description, Action onClick)
    {
        var card = new LinearLayout(context)
        {
            Orientation = Orientation.Horizontal,
            Clickable = true,
            Focusable = true,
            Background = ControlHelpers.Shape(context, Palette.Fill, 18),
            ContentDescription = heading
        };
        card.SetGravity(GravityFlags.CenterVertical);
        var pad = Dimens.Dp(context, 18);
        card.SetPadding(pad, pad, pad, pad);
        ControlHelpers.AddPressFeedback(card);
        card.Click += (_, _) => onClick();

        var iconBox = new FrameLayout(context)
        {
            Background = ControlHelpers.Shape(context, Palette.FillSecondary, 14)
        };
        var icon = new ImageView(context) { ImportantForAccessibility = ImportantForAccessibility.No };
        icon.SetImageResource(iconRes);
        icon.SetColorFilter(Palette.Text);
        var iconSize = Dimens.Dp(context, 24);
        iconBox.AddView(icon, new LayoutParams(iconSize, iconSize, GravityFlags.Center));
        var boxSize = Dimens.Dp(context, 48);
        card.AddView(iconBox, new LinearLayout.LayoutParams(boxSize, boxSize)
        {
            RightMargin = Dimens.Dp(context, 16)
        });

        var textCol = new LinearLayout(context) { Orientation = Orientation.Vertical };
        var title = ControlHelpers.Text(context, heading, TextRole.BodyStrong);
        TextStyles.ApplyFont(title, 16, 700);
        title.SetTextColor(Palette.Text);
        textCol.AddView(title, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            BottomMargin = Dimens.Dp(context, 3)
        });

        var desc = ControlHelpers.Text(context, description, TextRole.Body);
        TextStyles.ApplyFont(desc, 13, 400);
        desc.SetTextColor(Palette.SecondaryText);
        desc.SetLineSpacing(0, 1.35f);
        textCol.AddView(desc, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));

        card.AddView(textCol, new LinearLayout.LayoutParams(0, LayoutParams.WrapContent, 1f));
        card.LayoutParameters = new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            BottomMargin = Dimens.Dp(context, 12)
        };
        return card;
    }
}
