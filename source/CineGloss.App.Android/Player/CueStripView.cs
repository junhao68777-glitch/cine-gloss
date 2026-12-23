using Android.Content;
using Android.Graphics;
using Android.Views;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Player.Subtitles;

namespace CineGloss.App.Android.Player;

internal sealed class CueStripView : View
{
    private readonly PlayerViewModel model;
    private readonly Func<bool> tryJump;
    private readonly Action interacted;
    private readonly Paint segmentPaint = new(PaintFlags.AntiAlias);
    private readonly Paint currentPaint = new(PaintFlags.AntiAlias);
    private readonly Paint cursorPaint = new(PaintFlags.AntiAlias);
    private readonly RectF rect = new();
    private IReadOnlyList<CueStripSegment> lastSegments = [];
    private bool active;

    public CueStripView(Context context, PlayerViewModel model, Func<bool> tryJump, Action interacted) : base(context)
    {
        this.model = model;
        this.tryJump = tryJump;
        this.interacted = interacted;
        segmentPaint.Color = Color.Argb(56, 255, 255, 255);
        currentPaint.Color = Color.Argb(217, 255, 255, 255);
        cursorPaint.Color = Palette.White;
        ContentDescription = "句子条";
        Clickable = true;
    }

    public void Refresh(bool playing)
    {
        var hasCues = model.Subtitles?.HasCues == true;
        active = playing && hasCues && Visibility == ViewStates.Visible;
        Invalidate();
    }

    protected override void OnDraw(Canvas canvas)
    {
        base.OnDraw(canvas);
        if (model.Subtitles is not { Timeline: { Cues.Count: > 0 } timeline } subs || Width <= 0 || Height <= 0)
        {
            lastSegments = [];
            return;
        }

        var segments = CueStripWindow.Build(timeline.Cues, subs.Position, CueStripWindow.HalfSpan);
        lastSegments = segments;

        var barHeight = Dimens.Dp(Context!, 6);
        var radius = Dimens.Dp(Context!, 3);
        var top = (Height - barHeight) / 2f;
        var bottom = top + barHeight;
        foreach (var seg in segments)
        {
            rect.Set((float)(seg.Start * Width), top, (float)(seg.End * Width), bottom);
            canvas.DrawRoundRect(rect, radius, radius, seg.IsCurrent ? currentPaint : segmentPaint);
        }

        var lineW = Dimens.Dp(Context!, 2);
        var inset = Dimens.Dp(Context!, 4);
        var cx = Width / 2f;
        canvas.DrawRect(cx - lineW / 2f, inset, cx + lineW / 2f, Height - inset, cursorPaint);

        if (active && Visibility == ViewStates.Visible && IsAttachedToWindow && !model.IsPaused)
            PostInvalidateOnAnimation();
    }

    public override bool OnTouchEvent(MotionEvent? motion)
    {
        if (motion is null || Visibility != ViewStates.Visible || model.Subtitles?.HasCues != true || Width <= 0)
            return false;

        if (motion.ActionMasked == MotionEventActions.Down)
            return true;

        if (motion.ActionMasked == MotionEventActions.Up)
        {
            var fraction = Math.Clamp(motion.GetX() / Width, 0f, 1f);
            var hit = FindSegment(fraction);
            if (hit is not null && tryJump())
            {
                model.JumpToCue(hit.CueIndex);
                interacted();
            }
            return true;
        }
        return base.OnTouchEvent(motion);
    }

    private CueStripSegment? FindSegment(double fraction)
    {
        foreach (var seg in lastSegments)
        {
            if (fraction >= seg.Start && fraction <= seg.End)
                return seg;
        }
        var tolerance = Dimens.Dp(Context!, 8) / (double)Math.Max(1, Width);
        CueStripSegment? nearest = null;
        var best = tolerance;
        foreach (var seg in lastSegments)
        {
            var dist = Math.Min(Math.Abs(fraction - seg.Start), Math.Abs(fraction - seg.End));
            if (dist <= best)
            {
                best = dist;
                nearest = seg;
            }
        }
        return nearest;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            segmentPaint.Dispose();
            currentPaint.Dispose();
            cursorPaint.Dispose();
            rect.Dispose();
        }
        base.Dispose(disposing);
    }
}
