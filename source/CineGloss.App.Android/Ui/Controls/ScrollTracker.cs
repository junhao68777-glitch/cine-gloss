using Android.Views;
using Android.Widget;
using AndroidX.Core.View;
using CineGloss.Presentation.Navigation;

namespace CineGloss.App.Android.Ui.Controls;

/// <summary>
/// Remembers the item at the start of a scrolled list and puts it back after the list is rebuilt or resized.
/// The position only follows the user's own scrolling, never a layout pass or a restore.
/// </summary>
internal sealed class ScrollTracker
{
    private readonly bool horizontal;
    private readonly List<(string Key, View View)> items = [];
    private FrameLayout? scroller;
    private bool pending;

    public ScrollTracker(bool horizontal = false) => this.horizontal = horizontal;

    public ScrollAnchor? Position { get; set; }

    public void Attach(FrameLayout view)
    {
        scroller = view;
        view.ScrollChange += (_, _) =>
        {
            if (scroller == view && !pending && !view.IsInLayout)
                Position = Read();
        };
        view.LayoutChange += (_, args) =>
        {
            if (scroller == view && (args.Right - args.Left != args.OldRight - args.OldLeft ||
                                     args.Bottom - args.Top != args.OldBottom - args.OldTop))
                Restore();
        };
    }

    /// <summary>Forgets the items before the list is rebuilt. Call Restore once they are added again.</summary>
    public void Clear()
    {
        items.Clear();
        pending = true;
    }

    public void Add(string key, View view) => items.Add((key, view));

    public void Restore()
    {
        if (scroller is not { } view)
            return;
        pending = true;
        OneShotPreDrawListener.Add(view, new Java.Lang.Runnable(Apply));
        view.Invalidate();
    }

    private void Apply()
    {
        pending = false;
        if (scroller is not { } view || Position is not { } anchor)
            return;
        var index = ScrollAnchor.Find(items.Select(item => item.Key).ToArray(), anchor);
        if (index < 0)
            return;
        var (start, size) = Measure(items[index].View);
        var half = size / 2;
        var viewport = horizontal ? view.Width : view.Height;
        // A resized item must stay on screen.
        var target = start - Math.Clamp(anchor.Offset, -half, Math.Max(-half, viewport - half));
        if (horizontal)
            view.ScrollTo(target, 0);
        else
            view.ScrollTo(0, target);
    }

    // The item at the start is the first one whose middle has not been scrolled past.
    private ScrollAnchor? Read()
    {
        var scrolled = horizontal ? scroller!.ScrollX : scroller!.ScrollY;
        if (scrolled <= 0 || items.Count == 0)
            return null;
        var index = 0;
        var (start, size) = Measure(items[0].View);
        while (index < items.Count - 1 && start + size / 2 <= scrolled)
            (start, size) = Measure(items[++index].View);
        return new ScrollAnchor(items[index].Key, index, start - scrolled);
    }

    private (int Start, int Size) Measure(View item)
    {
        var start = 0;
        for (var view = item; view is not null && view != scroller; view = view.Parent as View)
            start += horizontal ? view.Left : view.Top;
        return (start, horizontal ? item.Width : item.Height);
    }
}
