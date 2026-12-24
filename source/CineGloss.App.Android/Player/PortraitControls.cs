using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Player.Translate;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Player.Translation;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player;

internal sealed class PortraitControls : LinearLayout
{
    private readonly PlaybackProgress progress;
    private readonly CueStripView cueStrip;
    private readonly SegmentedControl mode;
    private readonly CueButtons cueButtons;
    private readonly PlaybackIconButton play;
    private readonly PillButton speed;
    private readonly PlaybackIconButton audio;
    private readonly TranslateButton translateButton;
    private readonly LinearLayout options;
    private readonly LinearLayout bar;
    private bool opening;

    public FrameLayout SubtitleArea { get; }

    public PortraitControls(Context context, PlayerActivity activity, PlayerViewModel model, string title, string? episode,
        bool fullScreenButton) : base(context)
    {
        Orientation = Orientation.Vertical;
        SetBackgroundColor(Palette.Background);
        var under = new LinearLayout(context) { Orientation = Orientation.Vertical };
        under.SetPadding(Dimens.Dp(context, 16), Dimens.Dp(context, 2), Dimens.Dp(context, 16), Dimens.Dp(context, 8));
        progress = new PlaybackProgress(context, model, activity.ShowControls, activity.TryJump);
        if (fullScreenButton)
            progress.AddFullScreenButton(Resource.Drawable.ic_full, "全屏", activity.ToggleFullScreen);
        under.AddView(progress, new LayoutParams(LayoutParams.MatchParent, Dimens.Dp(context, 40)));
        cueStrip = new CueStripView(context, model, activity.TryJump, activity.ShowControls);
        under.AddView(cueStrip, new LayoutParams(LayoutParams.MatchParent, Dimens.Dp(context, 24)));

        options = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        options.SetGravity(GravityFlags.CenterVertical);
        mode = new SegmentedControl(context);
        mode.SetOptions(["原文", "双语", "译文"], 0);
        mode.SelectionChanged += (_, index) =>
        {
            if (!opening)
                model.SetSubtitleMode((SubtitleDisplayMode)index);
        };
        options.AddView(mode, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent));
        options.AddView(new View(context), new LayoutParams(0, 0, 1f));
        audio = new PlaybackIconButton(context, 48, 22);
        audio.SetIcon(Resource.Drawable.ic_cc, "音轨");
        audio.Click += (_, _) => activity.ShowAudioMenu(audio, above: false);
        speed = activity.NewSpeedButton(above: false);
        options.AddView(audio);
        options.AddView(speed, new LayoutParams(LayoutParams.WrapContent, Dimens.Dp(context, 48))
        {
            LeftMargin = Dimens.Dp(context, 6)
        });
        under.AddView(options, new LayoutParams(LayoutParams.MatchParent, Dimens.Dp(context, 48)));
        AddView(under);
        AddDivider(context);

        SubtitleArea = new FrameLayout(context);
        AddView(SubtitleArea, new LayoutParams(LayoutParams.MatchParent, 0, 1));

        AddDivider(context);
        bar = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        bar.SetGravity(GravityFlags.CenterVertical);
        bar.SetBackgroundColor(Palette.RaisedBackground);
        bar.SetPadding(Dimens.Dp(context, 14), Dimens.Dp(context, 8), Dimens.Dp(context, 14), Dimens.Dp(context, 18));

        cueButtons = new CueButtons(context, model, 26, activity.TryJump, activity.OnCueJumped);
        play = new PlaybackIconButton(context, 56, 28, filled: true);
        play.Click += (_, _) => activity.TogglePlay();

        bar.AddView(cueButtons.Loop);
        bar.AddView(new View(context), new LayoutParams(0, 0, 1f));
        bar.AddView(cueButtons.Previous);
        bar.AddView(new View(context), new LayoutParams(0, 0, 1f));
        bar.AddView(play, new LayoutParams(Dimens.Dp(context, 56), Dimens.Dp(context, 56)));
        bar.AddView(new View(context), new LayoutParams(0, 0, 1f));
        bar.AddView(cueButtons.Next);
        bar.AddView(new View(context), new LayoutParams(0, 0, 1f));
        translateButton = new TranslateButton(context, compactPortrait: true);
        translateButton.Click += (_, _) =>
        {
            if (!opening)
                activity.ToggleTranslatePage();
        };
        bar.AddView(translateButton, new LayoutParams(LayoutParams.WrapContent, Dimens.Dp(context, 48)));
        AddView(bar, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
    }

    private void AddDivider(Context context)
    {
        var divider = new View(context);
        divider.SetBackgroundColor(Palette.Divider);
        AddView(divider, new LayoutParams(LayoutParams.MatchParent, Dimens.Dp(context, 1)));
    }

    public void SetOpening(bool value)
    {
        opening = value;
        progress.SetOpening(value);
        cueStrip.Enabled = !value;
        options.Alpha = value ? 0.35f : 1f;
        bar.Alpha = value ? 0.35f : 1f;
        play.Enabled = !value;
        speed.Enabled = !value;
        audio.Enabled = !value;
        translateButton.Enabled = !value;
        mode.SetEnabledState(!value);
        cueButtons.SetOpening(value);
    }

    public void Update(PlayerViewModel model, SubtitleSettings settings)
    {
        progress.Update(model);
        speed.Label = PlayerActivity.SpeedLabel(model.Speed);
        audio.Enabled = !opening && (model.AudioTracks.Count > 0 || model.Subtitles is not null);
        play.SetIcon(model.IsPaused ? Resource.Drawable.ic_play : Resource.Drawable.ic_pause, model.IsPaused ? "播放" : "暂停");
        cueButtons.Update(model, opening);

        var subs = model.Subtitles;
        var displayOnly = subs?.IsDisplayOnly == true;
        mode.SetSelectedIndex(displayOnly ? 0 : (int)(subs?.EffectiveMode ?? SubtitleDisplayMode.Original));
        mode.SetEnabledState(!opening && subs is { Status: Presentation.Player.Subtitles.SubtitleLoadStatus.Ready } && !displayOnly);

        cueStrip.Visibility = settings.ShowCueStrip ? ViewStates.Visible : ViewStates.Gone;
        cueStrip.Refresh(!opening && !model.IsPaused);
    }

    public void UpdateTranslation(string text, ControlDot dot, bool enabled) =>
        translateButton.Update(text, dot, !opening && enabled);
}
