using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Text;
using Android.Text.Style;
using Android.Views;
using Android.Widget;
using AndroidX.RecyclerView.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Abstractions;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Player.Subtitles;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player;

internal sealed class PortraitSubtitleList : FrameLayout
{
    private readonly RecyclerView recycler;
    private readonly LinearLayoutManager layoutManager;
    private readonly CueAdapter adapter;
    private readonly PillButton backToCurrent;
    private IReadOnlyList<SubtitleListItem> items = [];
    private int currentIndex = -1;
    private SubtitleTextSize textSize = SubtitleTextSize.Medium;
    private bool following = true;

    public PortraitSubtitleList(Context context, PlayerViewModel model, Func<bool> tryJump) : base(context)
    {
        layoutManager = new LinearLayoutManager(context);
        recycler = new RecyclerView(context)
        {
            VerticalScrollBarEnabled = false
        };
        recycler.SetLayoutManager(layoutManager);
        recycler.SetItemAnimator(null);
        recycler.SetClipToPadding(false);
        recycler.SetPadding(0, Dp(8), 0, Dp(260));
        recycler.AddOnScrollListener(new DragListener(this));
        adapter = new CueAdapter(context, cueIndex =>
        {
            if (tryJump())
            {
                model.JumpToCue(cueIndex);
                FollowCurrent(animate: true);
            }
        });
        recycler.SetAdapter(adapter);
        AddView(recycler, new LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));

        backToCurrent = new PillButton(context)
        {
            Label = "回到当前句",
            Tone = ButtonTone.Primary,
            Elevation = Dp(8),
            Visibility = ViewStates.Gone
        };
        backToCurrent.SetMinimumHeight(Dp(40));
        backToCurrent.SetPadding(Dp(18), 0, Dp(18), 0);
        backToCurrent.Click += (_, _) => FollowCurrent(animate: true);
        AddView(backToCurrent, new LayoutParams(LayoutParams.WrapContent, Dp(40), GravityFlags.Bottom | GravityFlags.CenterHorizontal)
        {
            BottomMargin = Dp(12)
        });
    }

    public void Update(IReadOnlyList<SubtitleListItem> nextItems, int? nextCurrent, SubtitleTextSize nextSize, bool visible)
    {
        Visibility = visible ? ViewStates.Visible : ViewStates.Gone;
        if (!visible)
            return;

        var listChanged = !ReferenceEquals(items, nextItems);
        var sizeChanged = textSize != nextSize;
        var resolvedCurrent = nextCurrent ?? -1;
        var currentChanged = currentIndex != resolvedCurrent;

        if (listChanged || sizeChanged)
        {
            items = nextItems;
            textSize = nextSize;
            currentIndex = resolvedCurrent;
            adapter.Reset(items, currentIndex, textSize);
            if (following && currentIndex >= 0)
                recycler.Post(() => ScrollToCurrent(animate: false));
            return;
        }

        if (currentChanged)
        {
            var previous = currentIndex;
            currentIndex = resolvedCurrent;
            adapter.SetCurrent(previous, currentIndex);
            if (following && currentIndex >= 0)
                ScrollToCurrent(animate: true);
        }
    }

    public void FollowCurrent(bool animate)
    {
        following = true;
        backToCurrent.Visibility = ViewStates.Gone;
        if (currentIndex >= 0 && currentIndex < items.Count)
            ScrollToCurrent(animate);
    }

    private void OnUserDrag()
    {
        if (!following)
            return;
        following = false;
        backToCurrent.Visibility = ViewStates.Visible;
    }

    private void ScrollToCurrent(bool animate)
    {
        if (currentIndex < 0 || currentIndex >= items.Count)
            return;
        var offset = Dp(72);
        if (!animate)
        {
            layoutManager.ScrollToPositionWithOffset(currentIndex, offset);
            return;
        }
        var scroller = new TopOffsetScroller(Context!, offset)
        {
            TargetPosition = currentIndex
        };
        layoutManager.StartSmoothScroll(scroller);
    }

    private int Dp(float value) => Dimens.Dp(Context!, value);

    private sealed class DragListener(PortraitSubtitleList owner) : RecyclerView.OnScrollListener
    {
        public override void OnScrollStateChanged(RecyclerView recyclerView, int newState)
        {
            if (newState == RecyclerView.ScrollStateDragging)
                owner.OnUserDrag();
        }
    }

    private sealed class TopOffsetScroller(Context context, int offsetPx) : LinearSmoothScroller(context)
    {
        protected override int VerticalSnapPreference => SnapToStart;

        public override int CalculateDyToMakeVisible(View? view, int snapPreference) =>
            view is null ? 0 : base.CalculateDyToMakeVisible(view, snapPreference) + offsetPx;

        protected override int CalculateTimeForScrolling(int dx) =>
            Math.Clamp(base.CalculateTimeForScrolling(dx), 120, 220);
    }

    private sealed class CueAdapter(Context context, Action<int> jumpToCue) : RecyclerView.Adapter
    {
        private static readonly Color DimTranslation = Color.Argb(168, 255, 233, 168);

        private IReadOnlyList<SubtitleListItem> items = [];
        private int currentIndex = -1;
        private SubtitleTextSize textSize = SubtitleTextSize.Medium;

        public override int ItemCount => items.Count;

        public void Reset(IReadOnlyList<SubtitleListItem> nextItems, int nextCurrent, SubtitleTextSize nextSize)
        {
            items = nextItems;
            currentIndex = nextCurrent;
            textSize = nextSize;
            NotifyDataSetChanged();
        }

        public void SetCurrent(int previous, int next)
        {
            currentIndex = next;
            if (previous >= 0 && previous < items.Count)
                NotifyItemChanged(previous);
            if (next >= 0 && next < items.Count)
                NotifyItemChanged(next);
        }

        public override RecyclerView.ViewHolder OnCreateViewHolder(ViewGroup parent, int viewType)
        {
            var row = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            var lp = new RecyclerView.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            {
                LeftMargin = Dp(8),
                RightMargin = Dp(8)
            };
            row.LayoutParameters = lp;
            row.SetPadding(Dp(16), Dp(10), Dp(16), Dp(10));

            var ts = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
            ts.SetPadding(0, Dp(4), 0, 0);
            row.AddView(ts, new LinearLayout.LayoutParams(Dp(40), ViewGroup.LayoutParams.WrapContent));

            var column = new LinearLayout(context) { Orientation = Orientation.Vertical };
            var original = new TextView(context);
            original.SetIncludeFontPadding(false);
            var translation = new TextView(context);
            translation.SetIncludeFontPadding(false);
            var status = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
            column.AddView(original, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
            column.AddView(translation, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            {
                TopMargin = Dp(2)
            });
            column.AddView(status, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            {
                TopMargin = Dp(2)
            });
            row.AddView(column, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
            {
                LeftMargin = Dp(12)
            });

            return new RowHolder(row, ts, original, translation, status);
        }

        public override void OnBindViewHolder(RecyclerView.ViewHolder holder, int position)
        {
            var row = (RowHolder)holder;
            var item = items[position];
            var isCurrent = position == currentIndex;
            var (origSp, transSp) = isCurrent
                ? SubtitleSizes.ListCurrent(textSize)
                : SubtitleSizes.ListOther(textSize);

            row.Time.Text = item.StartText;

            if (isCurrent)
            {
                row.Root.Background = ControlHelpers.Shape(context, Palette.AccentSoft, 14);
                row.Root.Clickable = false;
                row.Root.SetOnClickListener(null);
            }
            else
            {
                var press = new StateListDrawable();
                press.AddState([global::Android.Resource.Attribute.StatePressed],
                    ControlHelpers.Shape(context, Palette.Fill, 14));
                press.AddState([], new ColorDrawable(Color.Transparent));
                row.Root.Background = press;
                row.Root.Clickable = true;
                var cueIndex = item.CueIndex;
                row.Root.SetOnClickListener(new ClickListener(() => jumpToCue(cueIndex)));
            }

            var line = item.Line;
            if (item.OriginalText is { Length: > 0 } origText)
            {
                row.Original.Visibility = ViewStates.Visible;
                TextStyles.ApplyFont(row.Original, origSp, isCurrent ? 600 : 400);
                row.Original.SetTextColor(isCurrent ? Palette.White : Palette.SecondaryText);
                row.Original.SetLineSpacing(0, isCurrent ? 1.35f : 1.25f);
                if (line.ShowFallbackTag)
                {
                    var builder = new SpannableStringBuilder(origText);
                    var start = builder.Length();
                    builder.Append("  未翻译，显示原文");
                    builder.SetSpan(new ForegroundColorSpan(Palette.FaintText), start, builder.Length(), SpanTypes.ExclusiveExclusive);
                    builder.SetSpan(new RelativeSizeSpan(0.65f), start, builder.Length(), SpanTypes.ExclusiveExclusive);
                    row.Original.SetText(builder, TextView.BufferType.Spannable);
                }
                else
                {
                    row.Original.Text = origText;
                }
            }
            else
            {
                row.Original.Visibility = ViewStates.Gone;
            }

            if (!string.IsNullOrEmpty(line.Translation))
            {
                row.Translation.Visibility = ViewStates.Visible;
                TextStyles.ApplyFont(row.Translation, line.TranslationUsesOriginalSize ? origSp : transSp,
                    line.TranslationUsesOriginalSize && isCurrent ? 600 : 400);
                row.Translation.SetTextColor(isCurrent ? Palette.Translation : DimTranslation);
                row.Translation.SetLineSpacing(0, 1.25f);
                row.Translation.Text = line.Translation;
            }
            else
            {
                row.Translation.Visibility = ViewStates.Gone;
            }

            if (string.IsNullOrEmpty(line.Translation) && !string.IsNullOrEmpty(line.StatusText))
            {
                row.Status.Visibility = ViewStates.Visible;
                row.Status.Text = line.StatusText;
            }
            else
            {
                row.Status.Visibility = ViewStates.Gone;
            }
        }

        private int Dp(float value) => Dimens.Dp(context, value);

        private sealed class RowHolder(View root, TextView time, TextView original, TextView translation, TextView status)
            : RecyclerView.ViewHolder(root)
        {
            public View Root { get; } = root;
            public TextView Time { get; } = time;
            public TextView Original { get; } = original;
            public TextView Translation { get; } = translation;
            public TextView Status { get; } = status;
        }

        private sealed class ClickListener(Action action) : Java.Lang.Object, IOnClickListener
        {
            public void OnClick(View? v) => action();
        }
    }
}
