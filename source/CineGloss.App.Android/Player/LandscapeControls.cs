using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Player;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player;

internal sealed class LandscapeControls : LinearLayout
{
    private readonly PlaybackProgress progress;
    private readonly CueStripView cueStrip;
    private readonly SegmentedControl mode;
    private readonly CueButtons cueButtons;
    private readonly PlaybackIconButton play;
    private readonly PillButton speed;
    private readonly PlaybackIconButton audio;
    private readonly FrameLayout row;
    private bool opening;

    public LandscapeControls(Context context, PlayerActivity activity, PlayerViewModel model) : base(context)
    {
        Orientation = Orientation.Vertical;
        var background = ControlHelpers.Shape(context, Palette.Frosted, 22);
        background.SetStroke(Dimens.Dp(context, 1), Palette.FrostedBorder);
        Background = background;
        SetPadding(Dimens.Dp(context, 14), Dimens.Dp(context, 4), Dimens.Dp(context, 14), Dimens.Dp(context, 8));

        progress = new PlaybackProgress(context, model, activity.ShowControls, activity.TryJump);
        AddView(progress, new LayoutParams(LayoutParams.MatchParent, Dimens.Dp(context, 32)));
        cueStrip = new CueStripView(context, model, activity.TryJump, activity.ShowControls);
        AddView(cueStrip, new LayoutParams(LayoutParams.MatchParent, Dimens.Dp(context, 24)));

        row = new FrameLayout(context);
        var options = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        options.SetGravity(GravityFlags.CenterVertical);
        mode = new SegmentedControl(context);
        mode.SetOptions(["原文", "双语", "译文"], 0);
        mode.SelectionChanged += (_, index) =>
        {
            if (!opening)
                model.SetSubtitleMode((SubtitleDisplayMode)index);
        };
        options.AddView(mode, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
        {
            RightMargin = Dimens.Dp(context, 6)
        });
        audio = new PlaybackIconButton(context, 48, 22);
        audio.SetIcon(Resource.Drawable.ic_cc, "音轨");
        audio.Click += (_, _) => activity.ShowAudioMenu(audio, above: true);
        speed = activity.NewSpeedButton(above: true);
        options.AddView(audio);
        options.AddView(speed, new LayoutParams(LayoutParams.WrapContent, Dimens.Dp(context, 48))
        {
            LeftMargin = Dimens.Dp(context, 6)
        });

        cueButtons = new CueButtons(context, model, 24, activity.TryJump, activity.OnCueJumped);
        var center = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        center.SetGravity(GravityFlags.CenterVertical);
        center.AddView(cueButtons.Previous);
        play = new PlaybackIconButton(context, 48, 32, filled: true);
        play.Click += (_, _) => activity.TogglePlay();
        center.AddView(play, new LayoutParams(Dimens.Dp(context, 48), Dimens.Dp(context, 48))
        {
            LeftMargin = Dimens.Dp(context, 6),
            RightMargin = Dimens.Dp(context, 6)
        });
        center.AddView(cueButtons.Next);

        var right = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        right.SetGravity(GravityFlags.CenterVertical);
        right.AddView(cueButtons.Loop);

        row.AddView(options, new FrameLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.MatchParent, GravityFlags.Left | GravityFlags.CenterVertical));
        row.AddView(center, new FrameLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.MatchParent, GravityFlags.Center));
        row.AddView(right, new FrameLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.MatchParent, GravityFlags.Right | GravityFlags.CenterVertical));
        AddView(row, new LayoutParams(LayoutParams.MatchParent, Dimens.Dp(context, 48)));
    }

    public void SetOpening(bool value)
    {
        opening = value;
        progress.SetOpening(value);
        cueStrip.Enabled = !value;
        row.Alpha = value ? 0.35f : 1f;
        play.Enabled = !value;
        speed.Enabled = !value;
        audio.Enabled = !value;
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
}
