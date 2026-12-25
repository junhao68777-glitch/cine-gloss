using Android.Views;
using Android.Views.Animations;

namespace CineGloss.App.Android.Ui.Theme;

public static class Motion
{
    public const long Immediate = 0;
    public const long Fast = 150;
    public const long Standard = 200;
    public const long Slow = 250;
    public const long Sliding = 400;
    public const long HeroTransition = 800;
    public const float PressedScale = 0.97f;

    private static readonly PathInterpolator Ease = new(0.2f, 0f, 0.2f, 1f);

    /// <summary>False while the system has animations switched off; read at each use.</summary>
    public static bool Enabled => global::Android.Animation.ValueAnimator.AreAnimatorsEnabled();

    public static void AttachPressScale(View view)
    {
        view.SetOnTouchListener(new PressScaleListener());
    }

    private sealed class PressScaleListener : Java.Lang.Object, View.IOnTouchListener
    {
        public bool OnTouch(View? view, MotionEvent? motionEvent)
        {
            if (view is null || motionEvent is null)
                return false;

            if (motionEvent.Action == MotionEventActions.Down)
            {
                view.Animate()!
                    .ScaleX(PressedScale)
                    .ScaleY(PressedScale)
                    .SetDuration(Fast)
                    .SetInterpolator(Ease);
            }
            else if (motionEvent.Action is MotionEventActions.Up or MotionEventActions.Cancel)
            {
                view.Animate()!
                    .ScaleX(1f)
                    .ScaleY(1f)
                    .SetDuration(Fast)
                    .SetInterpolator(Ease);
            }

            return false;
        }
    }
}
