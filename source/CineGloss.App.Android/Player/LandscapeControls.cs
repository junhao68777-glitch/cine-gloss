using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Player;

namespace CineGloss.App.Android.Player;

internal sealed class LandscapeControls : LinearLayout
{
    private readonly PlaybackProgress progress;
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

        progress = new PlaybackProgress(context, model, activity.ShowControls);
        AddView(progress, new LayoutParams(LayoutParams.MatchParent, Dimens.Dp(context, 32)));
        AddView(new Space(context), new LayoutParams(LayoutParams.MatchParent, Dimens.Dp(context, 24)));

        row = new FrameLayout(context);
        var options = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        audio = new PlaybackIconButton(context, 48, 22);
        audio.SetIcon(Resource.Drawable.ic_cc, "音轨");
        audio.Click += (_, _) => activity.ShowAudioMenu(audio, above: true);
        speed = activity.NewSpeedButton(above: true);
        options.AddView(audio);
        options.AddView(speed, new LayoutParams(LayoutParams.WrapContent, Dimens.Dp(context, 48))
        {
            LeftMargin = Dimens.Dp(context, 6)
        });
        play = new PlaybackIconButton(context, 48, 32, filled: true);
        play.Click += (_, _) => activity.TogglePlay();
        row.AddView(options, new FrameLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.MatchParent, GravityFlags.Left));
        row.AddView(play, new FrameLayout.LayoutParams(Dimens.Dp(context, 48), Dimens.Dp(context, 48), GravityFlags.Center));
        AddView(row, new LayoutParams(LayoutParams.MatchParent, Dimens.Dp(context, 48)));
    }

    public void SetOpening(bool value)
    {
        opening = value;
        progress.SetOpening(value);
        row.Alpha = value ? 0.35f : 1f;
        play.Enabled = !value;
        speed.Enabled = !value;
        audio.Enabled = !value;
    }

    public void Update(PlayerViewModel model)
    {
        progress.Update(model);
        speed.Label = PlayerActivity.SpeedLabel(model.Speed);
        audio.Enabled = !opening && (model.AudioTracks.Count > 0 || model.Subtitles is not null);
        play.SetIcon(model.IsPaused ? Resource.Drawable.ic_play : Resource.Drawable.ic_pause, model.IsPaused ? "播放" : "暂停");
    }
}
