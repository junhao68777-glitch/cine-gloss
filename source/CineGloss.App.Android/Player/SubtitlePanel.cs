using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Player.Translate;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Abstractions;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Player.Subtitles;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player;

internal sealed class SubtitlePanel : LinearLayout
{
    public enum PanelTab { Subtitles, Translation }

    private readonly SubtitleList list;
    private readonly SubtitleStatusView status;
    private readonly FrameLayout subtitlesHost;
    private readonly FrameLayout translateHost;
    private readonly TextView subtitleTab;
    private readonly TextView translateTab;
    private readonly View subtitleIndicator;
    private readonly View translateIndicator;
    private readonly int panelWidthPx;
    private PanelTab activeTab = PanelTab.Subtitles;
    private bool shown;

    public SubtitlePanel(
        Context context,
        PlayerViewModel model,
        bool tablet,
        Func<bool> tryJump,
        Action retrySubtitles,
        Action close,
        Action<PanelTab>? onTabChanged = null,
        Action? addSubtitle = null) : base(context)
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
        header.SetPadding(Dp(12), Dp(6), Dp(6), 0);

        var tabs = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        tabs.SetGravity(GravityFlags.CenterVertical);
        (var subTabView, subtitleTab, subtitleIndicator) = CreateTab(context, "字幕", () =>
        {
            SelectTab(PanelTab.Subtitles);
            onTabChanged?.Invoke(PanelTab.Subtitles);
        });
        (var trTabView, translateTab, translateIndicator) = CreateTab(context, "翻译", () =>
        {
            SelectTab(PanelTab.Translation);
            onTabChanged?.Invoke(PanelTab.Translation);
        });
        tabs.AddView(subTabView);
        tabs.AddView(trTabView, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
        {
            LeftMargin = Dp(8)
        });
        header.AddView(tabs, new LayoutParams(0, LayoutParams.WrapContent, 1f));

        var closeButton = new PlaybackIconButton(context, 48, 22);
        closeButton.SetIcon(Resource.Drawable.ic_x, "关闭");
        closeButton.Click += (_, _) => close();
        header.AddView(closeButton);
        AddView(header, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));

        var divider = new View(context);
        divider.SetBackgroundColor(Palette.Divider);
        AddView(divider, new LayoutParams(LayoutParams.MatchParent, Dp(Dimens.Hairline)));

        var body = new FrameLayout(context);
        subtitlesHost = new FrameLayout(context);
        list = new SubtitleList(context, model, tryJump, panelMode: true) { Visibility = ViewStates.Gone };
        status = new SubtitleStatusView(context, pill: false, retrySubtitles, addSubtitle) { Visibility = ViewStates.Gone };
        subtitlesHost.AddView(list, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        subtitlesHost.AddView(status, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));

        translateHost = new FrameLayout(context) { Visibility = ViewStates.Gone };

        body.AddView(subtitlesHost, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        body.AddView(translateHost, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        AddView(body, new LayoutParams(LayoutParams.MatchParent, 0, 1f));

        ApplyTabStyles();
    }

    public int PanelWidthPx => panelWidthPx;
    public PanelTab ActiveTab => activeTab;
    public bool IsTranslateTab => activeTab == PanelTab.Translation;

    public void AttachTranslateView(TranslatePanelView view)
    {
        if (view.Parent == translateHost)
            return;
        if (view.Parent is ViewGroup parent)
            parent.RemoveView(view);
        translateHost.RemoveAllViews();
        translateHost.AddView(view, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
    }

    public void SelectTab(PanelTab tab)
    {
        if (activeTab == tab)
            return;
        activeTab = tab;
        ApplyTabStyles();
        if (tab == PanelTab.Subtitles && shown)
            list.FollowCurrent(animate: false);
    }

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
            if (activeTab == PanelTab.Subtitles)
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

    private void ApplyTabStyles()
    {
        var subActive = activeTab == PanelTab.Subtitles;
        subtitleTab.SetTextColor(subActive ? Palette.White : Palette.SecondaryText);
        subtitleIndicator.Visibility = subActive ? ViewStates.Visible : ViewStates.Invisible;
        subtitlesHost.Visibility = subActive ? ViewStates.Visible : ViewStates.Gone;

        translateTab.SetTextColor(!subActive ? Palette.White : Palette.SecondaryText);
        translateIndicator.Visibility = !subActive ? ViewStates.Visible : ViewStates.Invisible;
        translateHost.Visibility = !subActive ? ViewStates.Visible : ViewStates.Gone;
    }

    private (LinearLayout Container, TextView Label, View Indicator) CreateTab(Context context, string text, Action onClick)
    {
        var container = new LinearLayout(context) { Orientation = Orientation.Vertical, Clickable = true, Focusable = true };
        container.SetGravity(GravityFlags.CenterHorizontal);
        container.SetMinimumWidth(Dp(56));
        container.SetPadding(Dp(8), Dp(8), Dp(8), 0);
        container.Click += (_, _) => onClick();

        var label = new TextView(context) { Text = text };
        TextStyles.ApplyFont(label, 16, 700);
        label.SetTextColor(Palette.SecondaryText);
        label.Gravity = GravityFlags.Center;
        container.AddView(label, new LayoutParams(LayoutParams.WrapContent, Dp(34)));

        var indicator = new View(context)
        {
            Background = ControlHelpers.Shape(context, Palette.Accent, 999),
            Visibility = ViewStates.Invisible
        };
        container.AddView(indicator, new LayoutParams(Dp(24), Dp(3)));
        ControlHelpers.AddPressFeedback(container);
        return (container, label, indicator);
    }

    private int Dp(float value) => Dimens.Dp(Context!, value);
}
