using Android.Content;
using Android.Graphics;
using Android.Widget;
using CineGloss.App.Android.Ui.Theme;
using PaintType = Android.Graphics.Paint;

namespace CineGloss.App.Android.Ui.Controls;

internal sealed class OutlinedTextView : TextView
{
    private static readonly Color StrokeColor = Color.Argb(217, 0, 0, 0);

    public OutlinedTextView(Context context) : base(context) { }

    protected override void OnDraw(Canvas canvas)
    {
        if (Layout is not { } layout || Paint is not { } paint)
        {
            base.OnDraw(canvas);
            return;
        }

        var savedColor = CurrentTextColor;
        var savedStyle = paint.GetStyle();
        var savedWidth = paint.StrokeWidth;
        var savedJoin = paint.StrokeJoin;
        var savedCap = paint.StrokeCap;

        canvas.Save();
        canvas.Translate(CompoundPaddingLeft, ExtendedPaddingTop);

        paint.SetStyle(PaintType.Style.Stroke);
        paint.StrokeWidth = Dimens.Dp(Context!, 3);
        paint.StrokeJoin = PaintType.Join.Round;
        paint.StrokeCap = PaintType.Cap.Round;
        paint.Color = StrokeColor;
        layout.Draw(canvas);

        paint.SetStyle(PaintType.Style.Fill);
        paint.StrokeWidth = 0;
        paint.Color = new Color(savedColor);
        layout.Draw(canvas);

        canvas.Restore();

        paint.SetStyle(savedStyle);
        paint.StrokeWidth = savedWidth;
        paint.StrokeJoin = savedJoin;
        paint.StrokeCap = savedCap;
    }
}
