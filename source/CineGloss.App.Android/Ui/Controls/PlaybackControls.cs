using Android.Content;
using ColorStateList = Android.Content.Res.ColorStateList;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Player;

namespace CineGloss.App.Android.Ui.Controls;

internal sealed class PlaybackIconButton : FrameLayout
{
    private readonly ImageView image;
    private readonly Color tint;

    public PlaybackIconButton(Context context, int size, int iconSize, bool filled = false) : base(context)
    {
        tint = filled ? Palette.Background : Palette.Text;
        var pixels = Dimens.Dp(context, size);
        LayoutParameters = new ViewGroup.LayoutParams(pixels, pixels);
        var iconPixels = Dimens.Dp(context, iconSize);
        image = new ImageView(context) { ImportantForAccessibility = ImportantForAccessibility.No };
        AddView(image, new LayoutParams(iconPixels, iconPixels, GravityFlags.Center));

        var backgrounds = new StateListDrawable();
        backgrounds.AddState([global::Android.Resource.Attribute.StatePressed],
            ControlHelpers.Shape(context, filled ? Palette.SecondaryText : Palette.FillSecondary, Dimens.PillRadius));
        backgrounds.AddState([], ControlHelpers.Shape(context, filled ? Palette.Text : Color.Transparent, Dimens.PillRadius));
        Background = backgrounds;
        Clickable = true;
        Focusable = true;
        ControlHelpers.AddPressFeedback(this);
    }

    public void SetIcon(int icon, string label)
    {
        image.SetImageResource(icon);
        image.SetColorFilter(tint);
        ContentDescription = label;
    }

    public void SetTint(Color color) => image.SetColorFilter(color);
}

internal sealed class PlaybackProgress : LinearLayout
{
    private const int Maximum = 10_000;
    private readonly TextView time;
    private readonly TextView remaining;
    private readonly SeekBar seek;
    private PlaybackIconButton? fullScreen;
    private bool dragging;
    private bool opening;

    public PlaybackProgress(Context context, PlayerViewModel model, Action interacted, Func<bool>? tryJump = null) : base(context)
    {
        Orientation = Orientation.Horizontal;
        SetGravity(GravityFlags.CenterVertical);
        time = ControlHelpers.Text(context, string.Empty, TextRole.Caption);
        remaining = ControlHelpers.Text(context, string.Empty, TextRole.Caption);
        seek = new SeekBar(context) { Max = Maximum, SplitTrack = false, ContentDescription = "播放进度" };
        seek.ProgressTintList = ColorStateList.ValueOf(Palette.White);
        seek.ProgressBackgroundTintList = ColorStateList.ValueOf(Palette.PlaybackProgressTrack);
        var thumb = ControlHelpers.Shape(context, Palette.White, 8);
        thumb.SetSize(Dimens.Dp(context, 16), Dimens.Dp(context, 16));
        seek.SetThumb(thumb);
        seek.SetPadding(Dimens.Dp(context, 8), 0, Dimens.Dp(context, 8), 0);
        seek.StartTrackingTouch += (_, _) => { dragging = true; interacted(); };
        seek.StopTrackingTouch += (_, _) =>
        {
            if (tryJump is not null && !tryJump())
                seek.Progress = CurrentProgress(model);
            else
                model.SeekTo(model.Duration * (seek.Progress / (double)Maximum));
            dragging = false;
            interacted();
        };
        seek.ProgressChanged += (_, args) =>
        {
            if (args.FromUser && !dragging)
            {
                if (tryJump is not null && !tryJump())
                    seek.Progress = CurrentProgress(model);
                else
                    model.SeekTo(model.Duration * (args.Progress / (double)Maximum));
            }
        };
        var gap = Dimens.Dp(context, 2);
        AddView(time);
        AddView(seek, new LayoutParams(0, Dimens.Dp(context, 32), 1) { LeftMargin = gap, RightMargin = gap });
        AddView(remaining);
    }

    public void AddFullScreenButton(int icon, string label, Action click)
    {
        fullScreen = new PlaybackIconButton(Context!, 40, 20);
        fullScreen.SetIcon(icon, label);
        fullScreen.Click += (_, _) => click();
        AddView(fullScreen, new LayoutParams(Dimens.Dp(Context!, 44), Dimens.Dp(Context!, 40)) { LeftMargin = Dimens.Dp(Context!, 6) });
    }

    public void SetOpening(bool value)
    {
        opening = value;
        if (fullScreen is not null)
        {
            fullScreen.Enabled = !value;
            fullScreen.Alpha = value ? 0.35f : 1f;
        }
        if (opening)
        {
            time.Text = "--:--";
            remaining.Text = "--:--";
            seek.Enabled = false;
            seek.Progress = 0;
            seek.Thumb?.SetAlpha(0);
        }
        else
        {
            seek.Thumb?.SetAlpha(255);
        }
    }

    public void Update(PlayerViewModel model)
    {
        if (opening)
            return;
        time.Text = model.PositionText;
        remaining.Text = model.RemainingText;
        seek.Enabled = model.Duration > TimeSpan.Zero;
        if (!dragging)
            seek.Progress = CurrentProgress(model);
    }

    private static int CurrentProgress(PlayerViewModel model) =>
        model.Duration > TimeSpan.Zero
            ? (int)Math.Clamp(model.Position / model.Duration * Maximum, 0, Maximum)
            : 0;
}
