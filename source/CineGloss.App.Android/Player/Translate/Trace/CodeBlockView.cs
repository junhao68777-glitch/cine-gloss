using System.Text;
using Android.Content;
using Android.Graphics;
using Android.Text;
using Android.Text.Style;
using Android.Views;
using Android.Widget;
using AndroidX.RecyclerView.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Player.Translation.Trace;

namespace CineGloss.App.Android.Player.Translate.Trace;

internal sealed class CodeBlockView : FrameLayout
{
    private readonly RecyclerView recycler;
    private readonly LineAdapter adapter;
    private readonly int maxBlockHeightPx;

    public CodeBlockView(Context context) : base(context)
    {
        Background = ControlHelpers.Shape(context, Palette.CodeBackground, 12);
        var stroke = ControlHelpers.Shape(context, Palette.CodeBackground, 12);
        stroke.SetStroke(Dimens.Dp(context, Dimens.Hairline), Palette.Divider);
        Background = stroke;
        ClipToOutline = true;

        var screenH = context.Resources?.DisplayMetrics?.HeightPixels ?? Dimens.Dp(context, 800);
        maxBlockHeightPx = (int)(screenH * 0.6f);

        adapter = new LineAdapter(context);
        recycler = new RecyclerView(context)
        {
            VerticalScrollBarEnabled = true,
            NestedScrollingEnabled = true
        };
        recycler.SetClipToPadding(false);
        recycler.SetPadding(Dimens.Dp(context, 12), Dimens.Dp(context, 10), Dimens.Dp(context, 12), Dimens.Dp(context, 10));
        recycler.SetLayoutManager(new LinearLayoutManager(context));
        recycler.SetAdapter(adapter);
        recycler.SetItemAnimator(null);
        recycler.AddOnItemTouchListener(new NestedScrollInterceptListener());

        var hScroll = new HorizontalScrollView(context)
        {
            FillViewport = true,
            HorizontalScrollBarEnabled = true
        };
        hScroll.AddView(recycler, new LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.MatchParent));
        AddView(hScroll, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
    }

    public void SetLines(IReadOnlyList<CodeLine> lines)
    {
        adapter.SetLines(lines);
        recycler.ScrollToPosition(0);
        RequestLayout();
    }

    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        var maxH = Math.Max(Dimens.Dp(Context!, 160), maxBlockHeightPx);
        var mode = MeasureSpec.GetMode(heightMeasureSpec);
        var size = MeasureSpec.GetSize(heightMeasureSpec);
        var cappedSpec = mode == MeasureSpecMode.Unspecified
            ? MeasureSpec.MakeMeasureSpec(maxH, MeasureSpecMode.AtMost)
            : MeasureSpec.MakeMeasureSpec(Math.Min(size, maxH), mode);
        base.OnMeasure(widthMeasureSpec, cappedSpec);
    }

    private static Color ColorFor(CodeKind kind) => kind switch
    {
        CodeKind.Key => Palette.CodeKey,
        CodeKind.String => Palette.CodeString,
        CodeKind.Number => Palette.CodeNumber,
        CodeKind.Literal => Palette.CodeLiteral,
        CodeKind.Header => Palette.CodeHeader,
        CodeKind.Comment or CodeKind.Time => Palette.FaintText,
        CodeKind.Redacted => Palette.SecondaryText,
        _ => Palette.CodePlain
    };

    private sealed class LineAdapter(Context context) : RecyclerView.Adapter
    {
        private IReadOnlyList<CodeLine> lines = [];

        public override int ItemCount => lines.Count;

        public void SetLines(IReadOnlyList<CodeLine> next)
        {
            lines = next;
            NotifyDataSetChanged();
        }

        public override RecyclerView.ViewHolder OnCreateViewHolder(ViewGroup parent, int viewType)
        {
            var tv = new TextView(context)
            {
                Typeface = Typeface.Monospace
            };
            TextStyles.ApplyFont(tv, 11.5f, 400);
            tv.SetSingleLine(true);
            tv.SetLineSpacing(0, 1.35f);
            tv.LayoutParameters = new RecyclerView.LayoutParams(
                ViewGroup.LayoutParams.WrapContent,
                ViewGroup.LayoutParams.WrapContent);
            return new LineHolder(tv);
        }

        public override void OnBindViewHolder(RecyclerView.ViewHolder holder, int position)
        {
            if (holder is not LineHolder lineHolder)
                return;
            var line = lines[position];
            var sb = new SpannableStringBuilder();
            foreach (var span in line.Spans)
            {
                if (string.IsNullOrEmpty(span.Text))
                    continue;
                var start = sb.Length();
                sb.Append(span.Text);
                var end = sb.Length();
                sb.SetSpan(new ForegroundColorSpan(ColorFor(span.Kind)), start, end, SpanTypes.ExclusiveExclusive);
                if (span.Kind == CodeKind.Redacted)
                    sb.SetSpan(new BackgroundColorSpan(Palette.CodeRedacted), start, end, SpanTypes.ExclusiveExclusive);
            }
            lineHolder.Text.SetText(sb, TextView.BufferType.Spannable);
        }
    }

    private sealed class LineHolder(TextView text) : RecyclerView.ViewHolder(text)
    {
        public TextView Text { get; } = text;
    }

    private sealed class NestedScrollInterceptListener : Java.Lang.Object, RecyclerView.IOnItemTouchListener
    {
        public bool OnInterceptTouchEvent(RecyclerView rv, MotionEvent e)
        {
            if (e.ActionMasked is MotionEventActions.Down or MotionEventActions.Move)
                rv.Parent?.Parent?.RequestDisallowInterceptTouchEvent(true);
            return false;
        }

        public void OnRequestDisallowInterceptTouchEvent(bool disallowIntercept) { }
        public void OnTouchEvent(RecyclerView rv, MotionEvent e) { }
    }
}
