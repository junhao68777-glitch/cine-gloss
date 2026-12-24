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

internal sealed class LandscapeControls : LinearLayout
{
    private readonly PlaybackProgress progress;
    private readonly CueStripView cueStrip;
    private readonly SegmentedControl mode;
    private readonly CueButtons cueButtons;
    private readonly PlaybackIconButton play;
    private readonly PillButton speed;
    private readonly PlaybackIconButton audio;
    private readonly TranslateButton translateButton;
    private readonly PlaybackIconButton listButton;
    private readonly ControlBarRow row;
    private bool opening;

    public LandscapeControls(Context context, PlayerActivity activity, PlayerViewModel model, bool fullScreenButton) : base(context)
    {
        Orientation = Orientation.Vertical;
        var background = ControlHelpers.Shape(context, Palette.Frosted, 22);
        background.SetStroke(Dimens.Dp(context, 1), Palette.FrostedBorder);
        Background = background;
        SetPadding(Dimens.Dp(context, 14), Dimens.Dp(context, 4), Dimens.Dp(context, 14), Dimens.Dp(context, 8));

        progress = new PlaybackProgress(context, model, activity.ShowControls, activity.TryJump);
        if (fullScreenButton)
            progress.AddFullScreenButton(Resource.Drawable.ic_unfull, "退出全屏", activity.ToggleFullScreen);
        AddView(progress, new LayoutParams(LayoutParams.MatchParent, Dimens.Dp(context, 40)));
        cueStrip = new CueStripView(context, model, activity.TryJump, activity.ShowControls);
        AddView(cueStrip, new LayoutParams(LayoutParams.MatchParent, Dimens.Dp(context, 24)));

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
        translateButton = new TranslateButton(context);
        translateButton.Click += (_, _) =>
        {
            if (!opening)
                activity.ToggleTranslatePage();
        };
        right.AddView(translateButton, new LayoutParams(LayoutParams.WrapContent, Dimens.Dp(context, 48))
        {
            LeftMargin = Dimens.Dp(context, 4)
        });
        listButton = new PlaybackIconButton(context, 48, 22);
        listButton.SetIcon(Resource.Drawable.ic_list, "字幕列表");
        listButton.Click += (_, _) =>
        {
            if (!opening)
                activity.ToggleSubtitleTab();
        };
        right.AddView(listButton, new LayoutParams(Dimens.Dp(context, 48), Dimens.Dp(context, 48))
        {
            LeftMargin = Dimens.Dp(context, 2)
        });

        row = new ControlBarRow(context, options, center, right, Dimens.Dp(context, 6));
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
        translateButton.Enabled = !value;
        listButton.Enabled = !value;
        mode.SetEnabledState(!value);
        cueButtons.SetOpening(value);
    }

    public void SetPanelOpen(bool open, bool tablet)
    {
        listButton.Selected = open;
        listButton.Background = open ? ControlHelpers.Shape(Context!, Palette.FillSelected, Dimens.PillRadius) : null;
        if (tablet)
        {
            mode.Visibility = ViewStates.Visible;
            translateButton.Visibility = ViewStates.Visible;
            listButton.Visibility = ViewStates.Visible;
        }
        else
        {
            mode.Visibility = open ? ViewStates.Gone : ViewStates.Visible;
            translateButton.Visibility = open ? ViewStates.Gone : ViewStates.Visible;
            listButton.Visibility = open ? ViewStates.Gone : ViewStates.Visible;
        }
        row.RequestLayout();
    }

    public void UpdateTranslation(string text, ControlDot dot, bool enabled) =>
        translateButton.Update(text, dot, !opening && enabled);

    public void Update(PlayerViewModel model, SubtitleSettings settings)
    {
        progress.Update(model);
        speed.Label = PlayerActivity.SpeedLabel(model.Speed);
        audio.Enabled = !opening && (model.AudioTracks.Count > 0 || model.Subtitles is not null);
        listButton.Enabled = !opening;
        play.SetIcon(model.IsPaused ? Resource.Drawable.ic_play : Resource.Drawable.ic_pause, model.IsPaused ? "播放" : "暂停");
        cueButtons.Update(model, opening);

        var subs = model.Subtitles;
        var displayOnly = subs?.IsDisplayOnly == true;
        mode.SetSelectedIndex(displayOnly ? 0 : (int)(subs?.EffectiveMode ?? SubtitleDisplayMode.Original));
        mode.SetEnabledState(!opening && subs is { Status: Presentation.Player.Subtitles.SubtitleLoadStatus.Ready } && !displayOnly);

        cueStrip.Visibility = settings.ShowCueStrip ? ViewStates.Visible : ViewStates.Gone;
        cueStrip.Refresh(!opening && !model.IsPaused);
    }

    private sealed class ControlBarRow : ViewGroup
    {
        private readonly View left;
        private readonly View center;
        private readonly View right;
        private readonly int gap;

        public ControlBarRow(Context context, View left, View center, View right, int gapPx) : base(context)
        {
            this.left = left;
            this.center = center;
            this.right = right;
            gap = gapPx;
            AddView(left);
            AddView(center);
            AddView(right);
        }

        protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
        {
            var width = MeasureSpec.GetSize(widthMeasureSpec);
            var height = MeasureSpec.GetSize(heightMeasureSpec);
            var hSpec = MeasureSpec.MakeMeasureSpec(height, MeasureSpecMode.AtMost);
            var wSpec = MeasureSpec.MakeMeasureSpec(width, MeasureSpecMode.AtMost);
            left.Measure(wSpec, hSpec);
            center.Measure(wSpec, hSpec);
            right.Measure(wSpec, hSpec);
            SetMeasuredDimension(width, Math.Max(height, Math.Max(left.MeasuredHeight, Math.Max(center.MeasuredHeight, right.MeasuredHeight))));
        }

        protected override void OnLayout(bool changed, int l, int t, int r, int b)
        {
            var width = r - l;
            var height = b - t;

            var lw = left.MeasuredWidth;
            var lh = left.MeasuredHeight;
            var lt = (height - lh) / 2;
            left.Layout(0, lt, lw, lt + lh);

            var rw = right.MeasuredWidth;
            var rh = right.MeasuredHeight;
            var rt = (height - rh) / 2;
            var rLeft = width - rw;
            right.Layout(rLeft, rt, width, rt + rh);

            var cw = center.MeasuredWidth;
            var ch = center.MeasuredHeight;
            var ct = (height - ch) / 2;
            var cLeft = (width - cw) / 2;
            if (cLeft < lw + gap)
                cLeft = lw + gap;
            if (cLeft + cw > rLeft - gap)
                cLeft = Math.Max(lw + gap, rLeft - gap - cw);
            center.Layout(cLeft, ct, cLeft + cw, ct + ch);
        }
    }
}
