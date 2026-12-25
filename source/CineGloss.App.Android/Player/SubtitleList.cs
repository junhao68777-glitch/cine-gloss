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
using CineGloss.Core.Input;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Player.Lookup;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Player.Touch;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player;

internal sealed class SubtitleList : FrameLayout
{
    private readonly RecyclerView recycler;
    private readonly LinearLayoutManager layoutManager;
    private readonly CueAdapter adapter;
    private readonly PillButton backToCurrent;
    private readonly bool panelMode;
    private IReadOnlyList<SubtitleListItem> items = [];
    private int currentIndex = -1;
    private SubtitleLine? currentListLine;
    private bool usesOnDemandButton;
    private bool allowTranslationToggle;
    private SubtitleTextSize textSize = SubtitleTextSize.Medium;
    private SubtitleTextSize translationSize = SubtitleTextSize.Medium;
    private bool following = true;
    private bool sheetPinned;
    private WordTapPending? pendingTap;
    private int? pendingTranslationCue;

    public SubtitleList(
        Context context,
        PlayerViewModel model,
        Func<bool> tryJump,
        Func<PlayerLookup?>? getLookup = null,
        Action<WordRef, long>? onWordTap = null,
        bool panelMode = false,
        Action<int>? onTranslationTap = null) : base(context)
    {
        this.panelMode = panelMode;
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
        adapter = new CueAdapter(
            context,
            cueIndex =>
            {
                if (tryJump())
                {
                    model.JumpToCue(cueIndex);
                    FollowCurrent(animate: true);
                }
            },
            getLookup,
            onWordTap,
            onTranslationTap,
            this,
            panelMode);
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

    public WordTextView? CurrentWordView =>
        !panelMode && currentIndex >= 0 && recycler.FindViewHolderForAdapterPosition(currentIndex) is RowHolder holder &&
        holder.Original.Visibility == ViewStates.Visible && holder.Original.CueIndex is not null
            ? holder.Original
            : null;

    public int CurrentRowHeightPx =>
        currentIndex >= 0 && recycler.FindViewHolderForAdapterPosition(currentIndex) is RowHolder holder
            ? holder.Root.Height
            : 0;

    public void EnsureCurrentVisibleAbove(int sheetHeightPx)
    {
        if (sheetHeightPx <= 0)
        {
            RestoreScrollOffset();
            return;
        }
        if (currentIndex < 0 || recycler.FindViewHolderForAdapterPosition(currentIndex) is not RowHolder holder)
            return;
        var listLoc = new int[2];
        recycler.GetLocationInWindow(listLoc);
        var visibleBottom = listLoc[1] + Height - sheetHeightPx;
        var rowLoc = new int[2];
        holder.Root.GetLocationInWindow(rowLoc);
        var rowBottom = rowLoc[1] + holder.Root.Height;
        if (rowBottom > visibleBottom)
        {
            sheetPinned = true;
            layoutManager.ScrollToPositionWithOffset(currentIndex, Dp(8));
        }
    }

    public void RestoreScrollOffset()
    {
        if (!sheetPinned)
            return;
        sheetPinned = false;
        if (following && currentIndex >= 0 && currentIndex < items.Count)
            ScrollToCurrent(animate: true);
    }

    public void Update(
        IReadOnlyList<SubtitleListItem> nextItems,
        int? nextCurrent,
        SubtitleTextSize nextSize,
        bool visible,
        SubtitleTextSize nextTranslationSize = SubtitleTextSize.Medium,
        SubtitleLine? nextCurrentLine = null,
        bool nextUsesOnDemand = false,
        bool nextAllowTranslationToggle = false)
    {
        Visibility = visible ? ViewStates.Visible : ViewStates.Gone;
        if (!visible)
            return;

        var listChanged = !ReferenceEquals(items, nextItems);
        var sizeChanged = textSize != nextSize || translationSize != nextTranslationSize;
        var resolvedCurrent = nextCurrent ?? -1;
        var currentChanged = currentIndex != resolvedCurrent;
        var currentLineChanged = !ReferenceEquals(currentListLine, nextCurrentLine) ||
            usesOnDemandButton != nextUsesOnDemand ||
            allowTranslationToggle != nextAllowTranslationToggle;

        if (listChanged || sizeChanged)
        {
            items = nextItems;
            textSize = nextSize;
            translationSize = nextTranslationSize;
            currentIndex = resolvedCurrent;
            currentListLine = nextCurrentLine;
            usesOnDemandButton = nextUsesOnDemand;
            allowTranslationToggle = nextAllowTranslationToggle;
            adapter.Reset(items, currentIndex, textSize, translationSize, currentListLine, usesOnDemandButton, allowTranslationToggle);
            if (following && currentIndex >= 0)
                recycler.Post(() => ScrollToCurrent(animate: false));
            return;
        }

        if (currentChanged || currentLineChanged)
        {
            var previous = currentIndex;
            currentIndex = resolvedCurrent;
            currentListLine = nextCurrentLine;
            usesOnDemandButton = nextUsesOnDemand;
            allowTranslationToggle = nextAllowTranslationToggle;
            adapter.SetCurrent(previous, currentIndex, currentListLine, usesOnDemandButton, allowTranslationToggle);
            if (currentChanged && following && currentIndex >= 0)
                ScrollToCurrent(animate: true);
        }
    }

    public void RefreshDecorations()
    {
        if (panelMode)
            return;
        if (currentIndex < 0 || recycler.FindViewHolderForAdapterPosition(currentIndex) is not RowHolder holder)
            return;
        if (currentIndex >= items.Count)
            return;
        var lookup = adapter.GetLookup?.Invoke();
        var line = items[currentIndex].Line;
        holder.Original.SetDecorations(lookup?.ForLine(line)?.Marks, lookup?.Card?.Span);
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
        pendingTap = null;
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
        if (!animate || !Motion.Enabled)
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

    private readonly record struct WordTapPending(WordRef Word, float WindowX, float WindowY, long TimeMs);

    private sealed class DragListener(SubtitleList owner) : RecyclerView.OnScrollListener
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

    internal sealed class RowHolder(
        View root,
        TextView time,
        WordTextView original,
        RevealTranslationButton revealButton,
        TranslationLineView translation,
        TextView status)
        : RecyclerView.ViewHolder(root)
    {
        public View Root { get; } = root;
        public TextView Time { get; } = time;
        public WordTextView Original { get; } = original;
        public RevealTranslationButton RevealButton { get; } = revealButton;
        public TranslationLineView Translation { get; } = translation;
        public TextView Status { get; } = status;
    }

    private sealed class CueAdapter(
        Context context,
        Action<int> jumpToCue,
        Func<PlayerLookup?>? getLookup,
        Action<WordRef, long>? onWordTap,
        Action<int>? onTranslationTap,
        SubtitleList owner,
        bool panelMode) : RecyclerView.Adapter
    {
        private static readonly Color DimTranslation = Color.Argb(168, 255, 233, 168);
        private static readonly PlayerGestureOptions GestureOptions = new(0, 0);

        private IReadOnlyList<SubtitleListItem> items = [];
        private int currentIndex = -1;
        private SubtitleLine? currentListLine;
        private bool usesOnDemandButton;
        private bool allowTranslationToggle;
        private SubtitleTextSize textSize = SubtitleTextSize.Medium;
        private SubtitleTextSize translationSize = SubtitleTextSize.Medium;

        public Func<PlayerLookup?>? GetLookup => getLookup;
        public override int ItemCount => items.Count;

        public void Reset(IReadOnlyList<SubtitleListItem> nextItems, int nextCurrent, SubtitleTextSize nextSize,
            SubtitleTextSize nextTranslationSize, SubtitleLine? nextCurrentLine, bool nextUsesOnDemand, bool nextAllowTranslationToggle)
        {
            items = nextItems;
            currentIndex = nextCurrent;
            textSize = nextSize;
            translationSize = nextTranslationSize;
            currentListLine = nextCurrentLine;
            usesOnDemandButton = nextUsesOnDemand;
            allowTranslationToggle = nextAllowTranslationToggle;
            NotifyDataSetChanged();
        }

        public void SetCurrent(int previous, int next, SubtitleLine? nextCurrentLine, bool nextUsesOnDemand, bool nextAllowTranslationToggle)
        {
            currentIndex = next;
            currentListLine = nextCurrentLine;
            usesOnDemandButton = nextUsesOnDemand;
            allowTranslationToggle = nextAllowTranslationToggle;
            if (previous >= 0 && previous < items.Count)
                NotifyItemChanged(previous);
            if (next >= 0 && next < items.Count && next != previous)
                NotifyItemChanged(next);
        }

        public override RecyclerView.ViewHolder OnCreateViewHolder(ViewGroup parent, int viewType)
        {
            var row = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            row.SetClipChildren(false);
            row.SetClipToPadding(false);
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
            column.SetClipChildren(false);
            column.SetClipToPadding(false);

            var origRow = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            origRow.SetGravity(GravityFlags.CenterVertical);
            origRow.SetClipChildren(false);
            origRow.SetClipToPadding(false);
            var original = new WordTextView(context) { Outlined = false };
            original.SetIncludeFontPadding(false);
            var revealButton = new RevealTranslationButton(context) { Visibility = ViewStates.Gone };
            origRow.AddView(original, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
            origRow.AddView(revealButton, new LinearLayout.LayoutParams(Dp(48), Dp(48)));

            var translation = new TranslationLineView(context, blurRadiusDp: 6f, outlined: false);
            translation.SetPadding(0, Dp(4), 0, Dp(4));
            var status = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
            column.AddView(origRow, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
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

            return new RowHolder(row, ts, original, revealButton, translation, status);
        }

        public override void OnBindViewHolder(RecyclerView.ViewHolder holder, int position)
        {
            var row = (RowHolder)holder;
            var item = items[position];
            var isCurrent = position == currentIndex;
            var (origSp, transSp) = panelMode
                ? (15f, 14f)
                : isCurrent
                    ? SubtitleSizes.ListCurrent(textSize, translationSize)
                    : SubtitleSizes.ListOther(textSize, translationSize);

            row.Time.Text = item.StartText;

            var line = !panelMode && isCurrent && currentListLine is { } active && active.CueIndex == item.CueIndex
                ? active
                : item.Line;

            var showButton = !panelMode && isCurrent && usesOnDemandButton &&
                line.Words is { Count: > 0 } &&
                string.IsNullOrEmpty(line.Translation) &&
                string.IsNullOrEmpty(line.StatusText);
            row.RevealButton.Visibility = showButton ? ViewStates.Visible : ViewStates.Gone;
            row.RevealButton.TranslationCueIndex = showButton ? line.CueIndex : null;

            if (isCurrent)
            {
                row.Root.Background = ControlHelpers.Shape(context, Palette.AccentSoft, 14);
                row.Root.Clickable = false;
                row.Root.SetOnClickListener(null);
                row.Root.SetOnTouchListener(!panelMode && (onWordTap is not null || onTranslationTap is not null)
                    ? new WordTouchListener(owner, row.Original, row.Translation, row.RevealButton, onWordTap, onTranslationTap, Dp(12), context.Resources?.DisplayMetrics?.Density ?? 1)
                    : null);
            }
            else
            {
                row.Root.SetOnTouchListener(null);
                var press = new StateListDrawable();
                press.AddState([global::Android.Resource.Attribute.StatePressed],
                    ControlHelpers.Shape(context, Palette.Fill, 14));
                press.AddState([], new ColorDrawable(Color.Transparent));
                row.Root.Background = press;
                row.Root.Clickable = true;
                var cueIndex = item.CueIndex;
                row.Root.SetOnClickListener(new ClickListener(() => jumpToCue(cueIndex)));
            }

            if (item.OriginalText is { Length: > 0 } origText)
            {
                row.Original.Visibility = ViewStates.Visible;
                TextStyles.ApplyFont(row.Original, origSp, isCurrent ? 600 : 400);
                row.Original.SetTextColor(isCurrent ? Palette.White : Palette.SecondaryText);
                row.Original.SetLineSpacing(0, isCurrent ? 1.35f : 1.25f);
                if (!panelMode && isCurrent && line.Words is { Count: > 0 })
                {
                    row.Original.SetLine(line);
                    var lookup = getLookup?.Invoke();
                    row.Original.SetDecorations(lookup?.ForLine(line)?.Marks, lookup?.Card?.Span);
                }
                else
                {
                    row.Original.SetDecorations(null, null);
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
            }
            else
            {
                row.Original.Visibility = ViewStates.Gone;
                row.Original.SetDecorations(null, null);
            }

            if (!string.IsNullOrEmpty(line.Translation))
            {
                row.Translation.Visibility = ViewStates.Visible;
                TextStyles.ApplyFont(row.Translation, line.TranslationUsesOriginalSize ? origSp : transSp,
                    line.TranslationUsesOriginalSize && isCurrent ? 600 : 400);
                row.Translation.SetTextColor(isCurrent ? Palette.Translation : DimTranslation);
                row.Translation.TranslationCueIndex = !panelMode && isCurrent && allowTranslationToggle ? line.CueIndex : null;
                row.Translation.SetTranslation(line.Translation, !panelMode && isCurrent && line.TranslationBlurred, isCurrent);
            }
            else
            {
                row.Translation.Visibility = ViewStates.Gone;
                row.Translation.TranslationCueIndex = null;
                row.Translation.SetRenderEffect(null);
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

        private sealed class WordTouchListener(
            SubtitleList owner,
            WordTextView wordView,
            TranslationLineView translationView,
            RevealTranslationButton revealButton,
            Action<WordRef, long>? onWordTap,
            Action<int>? onTranslationTap,
            float tolerancePx,
            float density) : Java.Lang.Object, IOnTouchListener
        {
            private static bool Hits(View target, float winX, float winY)
            {
                if (!target.IsShown || target.Width <= 0 || target.Height <= 0)
                    return false;
                var loc = new int[2];
                target.GetLocationInWindow(loc);
                return winX >= loc[0] && winX <= loc[0] + target.Width &&
                    winY >= loc[1] && winY <= loc[1] + target.Height;
            }

            public bool OnTouch(View? v, MotionEvent? e)
            {
                if (v is null || e is null)
                    return false;

                var loc = new int[2];
                v.GetLocationInWindow(loc);
                var winX = loc[0] + e.GetX();
                var winY = loc[1] + e.GetY();

                switch (e.ActionMasked)
                {
                    case MotionEventActions.Down:
                        owner.pendingTranslationCue = null;
                        owner.pendingTap = null;
                        if (onTranslationTap is not null)
                        {
                            if (revealButton.TranslationCueIndex is { } btnCue && Hits(revealButton, winX, winY))
                            {
                                owner.pendingTranslationCue = btnCue;
                                return true;
                            }
                            if (translationView.TranslationCueIndex is { } trCue && Hits(translationView, winX, winY))
                            {
                                owner.pendingTranslationCue = trCue;
                                return true;
                            }
                        }
                        if (onWordTap is null || !wordView.IsShown || wordView.CueIndex is not { } cueIndex)
                            return false;
                        var boxes = wordView.WordBoxesInWindow();
                        if (WordHitAreas.FindNearest(winX, winY, boxes, tolerancePx) is not { } wordIndex)
                            return true;
                        owner.pendingTap = new WordTapPending(new WordRef(cueIndex, wordIndex), winX, winY, e.EventTime);
                        return true;
                    case MotionEventActions.Move:
                        if (owner.pendingTap is { } moved)
                        {
                            var dx = (winX - moved.WindowX) / density;
                            var dy = (winY - moved.WindowY) / density;
                            if (dx * dx + dy * dy > GestureOptions.DirectionLockDp * GestureOptions.DirectionLockDp)
                                owner.pendingTap = null;
                        }
                        if (owner.pendingTranslationCue is not null && v.Parent is not null)
                            return true;
                        return true;
                    case MotionEventActions.Up:
                        if (owner.pendingTranslationCue is { } cueToToggle)
                        {
                            owner.pendingTranslationCue = null;
                            onTranslationTap?.Invoke(cueToToggle);
                            return true;
                        }
                        if (owner.pendingTap is { } tap && e.EventTime - tap.TimeMs < GestureOptions.HoldMs)
                        {
                            var dx = (winX - tap.WindowX) / density;
                            var dy = (winY - tap.WindowY) / density;
                            if (dx * dx + dy * dy <= GestureOptions.DirectionLockDp * GestureOptions.DirectionLockDp)
                                onWordTap?.Invoke(tap.Word, e.EventTime);
                        }
                        owner.pendingTap = null;
                        return true;
                    case MotionEventActions.Cancel:
                        owner.pendingTranslationCue = null;
                        owner.pendingTap = null;
                        return false;
                }
                return false;
            }
        }

        private sealed class ClickListener(Action action) : Java.Lang.Object, IOnClickListener
        {
            public void OnClick(View? v) => action();
        }
    }
}
