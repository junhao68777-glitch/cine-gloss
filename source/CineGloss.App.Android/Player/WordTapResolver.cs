using CineGloss.App.Android.Ui.Controls;
using CineGloss.Core.Input;
using CineGloss.Presentation.Player.Lookup;

namespace CineGloss.App.Android.Player;

internal sealed class WordTapResolver(Func<IEnumerable<WordTextView>> getViews, float tolerancePx)
{
    public WordRef? WordAt(float windowX, float windowY)
    {
        WordRef? bestRef = null;
        var bestDistance = double.PositiveInfinity;

        foreach (var view in getViews())
        {
            if (!view.IsShown || view.CueIndex is not { } cueIndex)
                continue;
            var boxes = view.WordBoxesInWindow();
            if (WordHitAreas.FindNearest(windowX, windowY, boxes, tolerancePx) is not { } wordIndex)
                continue;

            var box = boxes[wordIndex];
            var dx = windowX < box.Left ? box.Left - windowX : windowX > box.Right ? windowX - box.Right : 0;
            var dy = windowY < box.Top ? box.Top - windowY : windowY > box.Bottom ? windowY - box.Bottom : 0;
            var dist = dx * dx + dy * dy;
            if (dist < bestDistance)
            {
                bestDistance = dist;
                bestRef = new WordRef(cueIndex, wordIndex);
            }
        }
        return bestRef;
    }

    public CursorBox? BoxOf(WordSpan span)
    {
        foreach (var view in getViews())
        {
            if (!view.IsShown || view.CueIndex != span.CueIndex)
                continue;
            var boxes = view.WordBoxesInWindow();
            if (boxes.Count == 0)
                continue;
            var first = Math.Clamp(span.FirstWord, 0, boxes.Count - 1);
            var last = Math.Clamp(span.LastWord, first, boxes.Count - 1);
            var left = boxes[first].Left;
            var top = boxes[first].Top;
            var right = boxes[first].Right;
            var bottom = boxes[first].Bottom;
            for (var i = first + 1; i <= last; i++)
            {
                if (boxes[i].Left < left) left = boxes[i].Left;
                if (boxes[i].Top < top) top = boxes[i].Top;
                if (boxes[i].Right > right) right = boxes[i].Right;
                if (boxes[i].Bottom > bottom) bottom = boxes[i].Bottom;
            }
            return new CursorBox(left, top, right, bottom);
        }
        return null;
    }
}
