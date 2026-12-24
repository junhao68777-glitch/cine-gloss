using Android.Content;
using Android.Graphics;
using Android.Text;
using Android.Text.Style;
using Android.Widget;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Input;
using CineGloss.Core.Lexicon;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Player.Lookup;
using CineGloss.Presentation.Player.Subtitles;
using PaintType = Android.Graphics.Paint;

namespace CineGloss.App.Android.Ui.Controls;

internal sealed class WordTextView : TextView
{
    private static readonly Color StrokeColor = Color.Argb(217, 0, 0, 0);

    private readonly PaintType highlightPaint = new(PaintFlags.AntiAlias) { Color = Palette.WordHighlight };
    private readonly PaintType underlinePaint = new(PaintFlags.AntiAlias);
    private (int Start, int End)[] wordRanges = [];
    private IReadOnlyList<ExamMark>? marks;
    private WordSpan? highlight;

    public WordTextView(Context context) : base(context)
    {
        var padH = Dimens.Dp(context, 4);
        var padB = Dimens.Dp(context, 8);
        SetPadding(padH, Dimens.Dp(context, 2), padH, padB);
    }

    public bool Outlined { get; set; } = true;
    public int? CueIndex { get; private set; }

    public void SetLine(SubtitleLine line)
    {
        if (line.Words is not { Count: > 0 } words)
        {
            CueIndex = null;
            wordRanges = [];
            marks = null;
            highlight = null;
            Text = string.Empty;
            return;
        }

        CueIndex = line.CueIndex;
        var builder = new SpannableStringBuilder();
        var ranges = new List<(int Start, int End)>();
        foreach (var segment in words)
        {
            var start = builder.Length();
            builder.Append(segment.Text);
            if (segment.Kind == TextSegmentKind.Word)
                ranges.Add((start, builder.Length()));
        }
        wordRanges = ranges.ToArray();

        if (line.ShowFallbackTag)
        {
            var tagStart = builder.Length();
            builder.Append("  未翻译，显示原文");
            builder.SetSpan(new ForegroundColorSpan(Palette.FaintText), tagStart, builder.Length(), SpanTypes.ExclusiveExclusive);
            builder.SetSpan(new RelativeSizeSpan(0.6f), tagStart, builder.Length(), SpanTypes.ExclusiveExclusive);
            SetText(builder, BufferType.Spannable);
        }
        else
        {
            Text = builder.ToString();
        }
    }

    public void SetDecorations(IReadOnlyList<ExamMark>? nextMarks, WordSpan? nextHighlight)
    {
        var resolvedHighlight = nextHighlight is { } span && span.CueIndex == CueIndex ? span : null;
        if (ReferenceEquals(marks, nextMarks) && highlight == resolvedHighlight)
            return;
        marks = nextMarks;
        highlight = resolvedHighlight;
        Invalidate();
    }

    public IReadOnlyList<CursorBox> WordBoxesInWindow()
    {
        if (Layout is not { } layout || wordRanges.Length == 0)
            return [];

        var location = new int[2];
        GetLocationInWindow(location);
        var offsetX = location[0] + CompoundPaddingLeft;
        var offsetY = location[1] + ExtendedPaddingTop;

        var boxes = new CursorBox[wordRanges.Length];
        for (var i = 0; i < wordRanges.Length; i++)
        {
            var (start, end) = wordRanges[i];
            var hasRect = false;
            var left = float.PositiveInfinity;
            var top = float.PositiveInfinity;
            var right = float.NegativeInfinity;
            var bottom = float.NegativeInfinity;

            foreach (var rect in SegmentRects(layout, start, end))
            {
                hasRect = true;
                if (rect.Left < left) left = rect.Left;
                if (rect.Top < top) top = rect.Top;
                if (rect.Right > right) right = rect.Right;
                if (rect.Bottom > bottom) bottom = rect.Bottom;
            }

            boxes[i] = hasRect
                ? new CursorBox(offsetX + left, offsetY + top, offsetX + right, offsetY + bottom)
                : new CursorBox(0, 0, 0, 0);
        }
        return boxes;
    }

    protected override void OnDraw(Canvas canvas)
    {
        if (Layout is not { } layout || Paint is not { } paint)
        {
            base.OnDraw(canvas);
            return;
        }

        canvas.Save();
        canvas.Translate(CompoundPaddingLeft, ExtendedPaddingTop);

        if (highlight is { } span && wordRanges.Length > 0)
        {
            var first = Math.Clamp(span.FirstWord, 0, wordRanges.Length - 1);
            var last = Math.Clamp(span.LastWord, first, wordRanges.Length - 1);
            var expand = Dimens.DpF(Context!, 4);
            var radius = Dimens.DpF(Context!, 7);
            foreach (var rect in SegmentRects(layout, wordRanges[first].Start, wordRanges[last].End))
            {
                rect.Inset(-expand, -expand);
                canvas.DrawRoundRect(rect, radius, radius, highlightPaint);
            }
        }

        if (marks is { Count: > 0 } && wordRanges.Length > 0)
        {
            var stroke = Dimens.DpF(Context!, 2.5f);
            var underGap = Dimens.DpF(Context!, 6);
            underlinePaint.StrokeWidth = stroke;
            underlinePaint.StrokeCap = PaintType.Cap.Round;
            var count = Math.Min(marks.Count, wordRanges.Length);
            for (var i = 0; i < count; i++)
            {
                var mark = marks[i];
                if (mark == ExamMark.None)
                    continue;
                underlinePaint.Color = mark == ExamMark.Kaoyan ? Palette.Kaoyan : Palette.Cet6;
                var (start, end) = wordRanges[i];
                var firstLine = layout.GetLineForOffset(start);
                var lastLine = layout.GetLineForOffset(Math.Max(start, end - 1));
                for (var line = firstLine; line <= lastLine; line++)
                {
                    var segStart = Math.Max(start, layout.GetLineStart(line));
                    var segEnd = Math.Min(end, layout.GetLineVisibleEnd(line));
                    if (segEnd <= segStart)
                        continue;
                    var x1 = layout.GetPrimaryHorizontal(segStart);
                    var x2 = segEnd >= layout.GetLineVisibleEnd(line)
                        ? layout.GetLineRight(line)
                        : layout.GetPrimaryHorizontal(segEnd);
                    if (x2 < x1)
                        (x1, x2) = (x2, x1);
                    var y = layout.GetLineBaseline(line) + underGap;
                    canvas.DrawLine(x1, y, x2, y, underlinePaint);
                }
            }
        }

        if (Outlined)
        {
            var savedColor = CurrentTextColor;
            var savedStyle = paint.GetStyle();
            var savedWidth = paint.StrokeWidth;
            var savedJoin = paint.StrokeJoin;
            var savedCap = paint.StrokeCap;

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

            paint.SetStyle(savedStyle);
            paint.StrokeWidth = savedWidth;
            paint.StrokeJoin = savedJoin;
            paint.StrokeCap = savedCap;
        }
        else
        {
            paint.Color = new Color(CurrentTextColor);
            layout.Draw(canvas);
        }

        canvas.Restore();
    }

    private static List<RectF> SegmentRects(Layout layout, int start, int end)
    {
        var rects = new List<RectF>();
        if (end <= start)
            return rects;

        var firstLine = layout.GetLineForOffset(start);
        var lastLine = layout.GetLineForOffset(Math.Max(start, end - 1));
        for (var line = firstLine; line <= lastLine; line++)
        {
            var lineStart = layout.GetLineStart(line);
            var lineVisibleEnd = layout.GetLineVisibleEnd(line);
            var segStart = Math.Max(start, lineStart);
            var segEnd = Math.Min(end, lineVisibleEnd);
            if (segEnd <= segStart)
                continue;

            var x1 = layout.GetPrimaryHorizontal(segStart);
            var x2 = segEnd >= lineVisibleEnd
                ? layout.GetLineRight(line)
                : layout.GetPrimaryHorizontal(segEnd);
            if (x2 < x1)
                (x1, x2) = (x2, x1);

            var top = layout.GetLineTop(line);
            var bottom = layout.GetLineBottom(line);
            rects.Add(new RectF(x1, top, x2, bottom));
        }
        return rects;
    }
}
