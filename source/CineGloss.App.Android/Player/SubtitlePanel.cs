using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Abstractions;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Player.Subtitles;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player;

internal sealed class SubtitlePanel : LinearLayout
{
    private readonly SubtitleList list;
    private readonly SubtitleStatusView status;
    private readonly int panelWidthPx;
    private bool shown;

    public SubtitlePanel(
        Context context,
        PlayerViewModel model,
        bool tablet,
        Func<bool> tryJump,
        Action retrySubtitles,
        Action close) : base(context)
    {
        panelWidthPx = Dimens.Dp(context, tablet ? Dimens.TabletSidePanelWidth : Dimens.PhoneSidePanelWidth);
        Orientation = Orientation.Vertical;
        var bg = ControlHelpers.Shape(context, Palette.PanelBackground, Dimens.PanelRadius);
        bg.SetStroke(Dimens.Dp(context, Dimens.Hairline), Palette.Divider);
        Background = bg;
        Elevation = Dimens.Dp(context, 12);
        Clickable = true;
        Visibility = ViewStates.Gone;

        var header = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        header.SetGravity(GravityFlags.CenterVertical);
        header.SetPadding(Dp(16), Dp(10), Dp(10), Dp(6));
        var title = new TextView(context) { Text = "字幕" };
        TextStyles.ApplyFont(title, 17, 700);
        title.SetTextColor(Palette.White);
        header.AddView(title, new LayoutParams(0, LayoutParams.WrapContent, 1f));
        var closeButton = new PlaybackIconButton(context, 48, 22);
        closeButton.SetIcon(Resource.Drawable.ic_x, "关闭");
        closeButton.Click += (_, _) => close();
        header.AddView(closeButton);
        AddView(header, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));

        var body = new FrameLayout(context);
        list = new SubtitleList(context, model, tryJump, panelMode: true) { Visibility = ViewStates.Gone };
        status = new SubtitleStatusView(context, pill: false, retrySubtitles) { Visibility = ViewStates.Gone };
        body.AddView(list, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        body.AddView(status, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        AddView(body, new LayoutParams(LayoutParams.MatchParent, 0, 1f));
    }

    public int PanelWidthPx => panelWidthPx;

    public void SetOpen(bool open, bool animate)
    {
        if (shown == open && Visibility == (open ? ViewStates.Visible : ViewStates.Gone))
            return;
        shown = open;
        Animate()?.Cancel();
        if (open)
        {
            Visibility = ViewStates.Visible;
            if (animate)
            {
                TranslationX = panelWidthPx + Dp(10);
                Animate()!.TranslationX(0).SetDuration(200).Start();
            }
            else
            {
                TranslationX = 0;
            }
            list.FollowCurrent(animate: false);
        }
        else
        {
            Visibility = ViewStates.Gone;
            TranslationX = 0;
        }
    }

    public void Update(PlayerSubtitles? subs, bool isServerMedia, bool opening)
    {
        var ready = !opening && subs is { Status: SubtitleLoadStatus.Ready, ListItems.Count: > 0 };
        list.Update(subs?.ListItems ?? [], subs?.CurrentListIndex, SubtitleTextSize.Medium, ready);
        if (ready)
            status.Visibility = ViewStates.Gone;
        else
            status.Update(subs, isServerMedia, opening, controlsVisible: true);
    }

    public void FollowCurrent(bool animate) => list.FollowCurrent(animate);

    private int Dp(float value) => Dimens.Dp(Context!, value);
}
