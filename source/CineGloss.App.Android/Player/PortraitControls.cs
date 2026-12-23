using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Player;

namespace CineGloss.App.Android.Player;

internal sealed class PortraitControls : LinearLayout
{
    private readonly PlaybackProgress progress;
    private readonly PlaybackIconButton play;
    private readonly PillButton speed;
    private readonly PlaybackIconButton audio;
    private readonly LinearLayout options;
    private readonly FrameLayout bar;
    private bool opening;

    public PortraitControls(Context context, PlayerActivity activity, PlayerViewModel model, string title, string? episode) : base(context)
    {
        Orientation = Orientation.Vertical;
        SetBackgroundColor(Palette.Background);
        var under = new LinearLayout(context) { Orientation = Orientation.Vertical };
        under.SetPadding(Dimens.Dp(context, 16), Dimens.Dp(context, 2), Dimens.Dp(context, 16), Dimens.Dp(context, 8));
        progress = new PlaybackProgress(context, model, activity.ShowControls);
        under.AddView(progress, new LayoutParams(LayoutParams.MatchParent, Dimens.Dp(context, 32)));
        under.AddView(new Space(context), new LayoutParams(LayoutParams.MatchParent, Dimens.Dp(context, 24)));

        options = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        options.SetGravity(GravityFlags.Right);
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

        var headings = new LinearLayout(context) { Orientation = Orientation.Vertical };
        headings.SetPadding(Dimens.Dp(context, 16), Dimens.Dp(context, 14), Dimens.Dp(context, 16), 0);
        headings.AddView(ControlHelpers.Text(context, title, TextRole.SectionTitle));
        if (episode is not null)
            headings.AddView(ControlHelpers.Text(context, episode, TextRole.Caption));
        AddView(headings, new LayoutParams(LayoutParams.MatchParent, 0, 1));

        AddDivider(context);
        bar = new FrameLayout(context);
        bar.SetBackgroundColor(Palette.RaisedBackground);
        bar.SetPadding(Dimens.Dp(context, 14), Dimens.Dp(context, 8), Dimens.Dp(context, 14), Dimens.Dp(context, 18));
        play = new PlaybackIconButton(context, 56, 28, filled: true);
        play.Click += (_, _) => activity.TogglePlay();
        bar.AddView(play, new FrameLayout.LayoutParams(Dimens.Dp(context, 56), Dimens.Dp(context, 56), GravityFlags.Center));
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
        options.Alpha = value ? 0.35f : 1f;
        bar.Alpha = value ? 0.35f : 1f;
        play.Enabled = !value;
        speed.Enabled = !value;
        audio.Enabled = !value;
    }

    public void Update(PlayerViewModel model)
    {
        progress.Update(model);
        speed.Label = PlayerActivity.SpeedLabel(model.Speed);
        audio.Enabled = !opening && model.AudioTracks.Count > 0;
        play.SetIcon(model.IsPaused ? Resource.Drawable.ic_play : Resource.Drawable.ic_pause, model.IsPaused ? "播放" : "暂停");
    }
}
