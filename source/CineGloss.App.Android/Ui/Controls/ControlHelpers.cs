using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Theme;

namespace CineGloss.App.Android.Ui.Controls;

internal static class ControlHelpers
{
    public static GradientDrawable Shape(Context context, Color fill, float radius)
    {
        var background = new GradientDrawable();
        background.SetColor(fill);
        background.SetCornerRadius(Dimens.Dp(context, radius));
        return background;
    }

    public static TextView Text(Context context, string text, TextRole role, bool tablet = false)
    {
        var view = new TextView(context) { Text = text };
        TextStyles.Apply(view, role, tablet);
        return view;
    }

    public static void AddPressFeedback(View view)
    {
        Motion.AttachPressScale(view);
    }
}

public static class AndroidViewExtensions
{
    public static void SetBackground(this View view, Drawable background) => view.Background = background;

}
