using Android.Content;
using Android.Views;
using CineGloss.App.Android.Ui.Theme;

namespace CineGloss.App.Android.Ui.Controls;

internal sealed class WrappingRow(Context context, float spacing) : ViewGroup(context)
{
    private readonly List<(View Child, int Left, int Top)> positions = [];

    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        positions.Clear();
        var limit = MeasureSpec.GetSize(widthMeasureSpec);
        var gap = Dimens.Dp(Context!, spacing);
        var left = 0;
        var top = 0;
        var rowHeight = 0;
        var contentWidth = 0;
        for (var index = 0; index < ChildCount; index++)
        {
            var child = GetChildAt(index)!;
            if (child.Visibility == ViewStates.Gone)
                continue;
            child.Measure(MeasureSpec.MakeMeasureSpec(limit, MeasureSpecMode.AtMost),
                MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified));
            if (left > 0 && left + child.MeasuredWidth > limit)
            {
                top += rowHeight + gap;
                left = 0;
                rowHeight = 0;
            }

            positions.Add((child, left, top));
            rowHeight = Math.Max(rowHeight, child.MeasuredHeight);
            contentWidth = Math.Max(contentWidth, left + child.MeasuredWidth);
            left += child.MeasuredWidth + gap;
        }

        SetMeasuredDimension(ResolveSize(contentWidth, widthMeasureSpec), ResolveSize(top + rowHeight, heightMeasureSpec));
    }

    protected override void OnLayout(bool changed, int left, int top, int right, int bottom)
    {
        foreach (var (child, x, y) in positions)
            child.Layout(x, y, x + child.MeasuredWidth, y + child.MeasuredHeight);
    }
}
