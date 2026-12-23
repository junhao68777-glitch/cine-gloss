using Android.Content;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Input;
using CineGloss.Presentation.Player;

namespace CineGloss.App.Android.Player;

internal sealed class CueButtons
{
    public PlaybackIconButton Previous { get; }
    public PlaybackIconButton Next { get; }
    public PlaybackIconButton Loop { get; }

    public CueButtons(Context context, PlayerViewModel model, int iconSize, Func<bool> tryJump, Action onJumped)
    {
        Previous = new PlaybackIconButton(context, 48, iconSize);
        Previous.SetIcon(Resource.Drawable.ic_previous, "上一句");
        Previous.Click += (_, _) =>
        {
            if (!tryJump())
                return;
            model.Handle(new InputCommand(InputAction.PreviousCue));
            onJumped();
        };

        Next = new PlaybackIconButton(context, 48, iconSize);
        Next.SetIcon(Resource.Drawable.ic_next, "下一句");
        Next.Click += (_, _) =>
        {
            if (!tryJump())
                return;
            model.Handle(new InputCommand(InputAction.NextCue));
            onJumped();
        };

        Loop = new PlaybackIconButton(context, 48, 22);
        Loop.SetIcon(Resource.Drawable.ic_loop, "单句循环");
        Loop.Click += (_, _) =>
        {
            if (!tryJump())
                return;
            model.Handle(new InputCommand(InputAction.ToggleCueLoop));
            onJumped();
        };
    }

    public void SetOpening(bool opening)
    {
        Previous.Enabled = !opening;
        Next.Enabled = !opening;
        Loop.Enabled = !opening;
    }

    public void Update(PlayerViewModel model, bool opening)
    {
        if (opening)
            return;
        var hasCues = model.HasCues;
        var alpha = hasCues ? 1f : 0.35f;
        Previous.Alpha = alpha;
        Next.Alpha = alpha;
        Loop.Alpha = alpha;
        var looping = model.Subtitles?.IsLooping == true;
        Loop.SetTint(looping ? Palette.Accent : Palette.Text);
        Loop.ContentDescription = looping ? "单句循环，已开启" : "单句循环";
    }
}
