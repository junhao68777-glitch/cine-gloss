using Android.Content;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Input;
using CineGloss.Presentation.Player.Lookup;
using CineGloss.Presentation.Player.Touch;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player;

internal sealed class LookupCardHost : FrameLayout
{
    private static readonly PlayerGestureOptions GestureOptions = new(0, 0);

    private readonly LinearLayout sheetContainer;
    private readonly View grabHandle;
    private readonly ScrollView scroll;
    private readonly LookupCardView cardView;
    private readonly Func<WordSpan, CursorBox?> getWordBox;
    private readonly Func<int?> getSubtitleTopInWindow;
    private readonly Func<int> getRightInsetPx;
    private readonly Func<float, float, WordRef?> wordAt;
    private readonly Action<WordRef, long> onWordTap;
    private readonly Action onDismiss;
    private readonly Action<int> onSheetHeightChanged;
    private readonly IAppLog log;
    private readonly float density;

    private bool isLandscape;
    private bool isOpen;
    private bool logPending;
    private long tapEventTimeMs;
    private VelocityTracker? velocity;
    private bool draggingSheet;
    private float dragStartRawY;
    private bool outsideDown;
    private float outsideDownX;
    private float outsideDownY;
    private long outsideDownTime;

    public LookupCardHost(
        Context context,
        Func<WordSpan, CursorBox?> getWordBox,
        Func<int?> getSubtitleTopInWindow,
        Func<int> getRightInsetPx,
        Func<float, float, WordRef?> wordAt,
        Action<WordRef, long> onWordTap,
        Action onDismiss,
        Action<int> onSheetHeightChanged,
        IAppLog log) : base(context)
    {
        this.getWordBox = getWordBox;
        this.getSubtitleTopInWindow = getSubtitleTopInWindow;
        this.getRightInsetPx = getRightInsetPx;
        this.wordAt = wordAt;
        this.onWordTap = onWordTap;
        this.onDismiss = onDismiss;
        this.onSheetHeightChanged = onSheetHeightChanged;
        this.log = log;
        density = context.Resources?.DisplayMetrics?.Density ?? 1f;

        Visibility = ViewStates.Gone;
        Clickable = true;
        Focusable = true;

        sheetContainer = new LinearLayout(context)
        {
            Orientation = Orientation.Vertical,
            Elevation = Dp(16)
        };
        grabHandle = new View(context);
        var handleBg = new GradientDrawable();
        handleBg.SetColor(Palette.FillSelected);
        handleBg.SetCornerRadius(Dp(4));
        grabHandle.Background = handleBg;
        sheetContainer.AddView(grabHandle, new LinearLayout.LayoutParams(Dp(36), Dp(4))
        {
            Gravity = GravityFlags.CenterHorizontal,
            TopMargin = Dp(2),
            BottomMargin = Dp(12)
        });

        scroll = new ScrollView(context)
        {
            VerticalScrollBarEnabled = false,
            FillViewport = false
        };
        cardView = new LookupCardView(context);
        scroll.AddView(cardView, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
        sheetContainer.AddView(scroll, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
        AddView(sheetContainer, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent));
    }

    public bool IsOpen => isOpen;

    public void RecordTapTime(long eventTimeMs)
    {
        tapEventTimeMs = eventTimeMs;
        logPending = eventTimeMs > 0;
    }

    public void Show(LookupCard card, bool landscape)
    {
        var wasOpen = isOpen;
        isOpen = true;
        isLandscape = landscape;

        cardView.Bind(card);
        scroll.ScrollTo(0, 0);
        sheetContainer.Animate()?.Cancel();
        sheetContainer.TranslationY = 0;

        if (landscape)
        {
            grabHandle.Visibility = ViewStates.Gone;
            var bg = new GradientDrawable();
            bg.SetColor(Palette.Frosted);
            bg.SetCornerRadius(Dp(18));
            bg.SetStroke(Dp(1), Palette.CardBorder);
            sheetContainer.Background = bg;
            sheetContainer.SetPadding(Dp(16), Dp(14), Dp(16), Dp(14));
            onSheetHeightChanged(0);
        }
        else
        {
            grabHandle.Visibility = ViewStates.Visible;
            var bg = new GradientDrawable();
            bg.SetColor(Palette.LookupSheetBackground);
            var r = Dp(22);
            bg.SetCornerRadii([r, r, r, r, 0, 0, 0, 0]);
            sheetContainer.Background = bg;
            sheetContainer.SetPadding(Dp(20), Dp(8), Dp(20), Dp(24));
        }

        Visibility = ViewStates.Visible;
        PositionCard(card.Span);

        if (!wasOpen)
        {
            sheetContainer.Alpha = 0f;
            if (!landscape)
                sheetContainer.TranslationY = Dp(28);
            sheetContainer.Animate()!.Alpha(1f).TranslationY(0).SetDuration(120).Start();
        }
        else
        {
            sheetContainer.Alpha = 1f;
        }

        if (logPending)
        {
            logPending = false;
            var started = tapEventTimeMs;
            ViewTreeObserver?.AddOnPreDrawListener(new FirstDrawLogger(this, () =>
            {
                var ms = Math.Max(0, SystemClock.UptimeMillis() - started);
                log.Write("lookup.open", $"ms={ms}");
            }));
        }
    }

    public void Hide()
    {
        if (!isOpen)
            return;
        isOpen = false;
        logPending = false;
        draggingSheet = false;
        outsideDown = false;
        velocity?.Recycle();
        velocity = null;
        sheetContainer.Animate()?.Cancel();
        Visibility = ViewStates.Gone;
        onSheetHeightChanged(0);
    }

    private void PositionCard(WordSpan span)
    {
        var rootLoc = new int[2];
        GetLocationInWindow(rootLoc);
        var innerLeft = PaddingLeft;
        var innerTop = PaddingTop;
        var innerRight = Math.Max(innerLeft, Width - PaddingRight);
        var innerBottom = Math.Max(innerTop, Height - PaddingBottom);
        var rightInset = isLandscape ? getRightInsetPx() : 0;
        var areaRight = Math.Max(innerLeft, innerRight - rightInset);
        var areaWidth = Math.Max(Dp(120), areaRight - innerLeft);
        var areaHeight = Math.Max(Dp(120), innerBottom - innerTop);

        if (Width == 0 || Height == 0)
        {
            Post(() => { if (isOpen) PositionCard(span); });
            return;
        }

        if (isLandscape)
        {
            var cardWidth = Math.Min(Dp(Dimens.LookupCardWidth), Math.Max(Dp(160), areaWidth - Dp(24)));
            var subtitleTopWin = getSubtitleTopInWindow();
            var subtitleTopLocal = subtitleTopWin is { } winY
                ? winY - rootLoc[1]
                : innerBottom - Dp(120);
            var maxHeight = Math.Max(Dp(100), (subtitleTopLocal - Dp(10)) - (innerTop + Dp(12)));

            var wSpec = MeasureSpec.MakeMeasureSpec(cardWidth, MeasureSpecMode.Exactly);
            var hSpec = MeasureSpec.MakeMeasureSpec(maxHeight, MeasureSpecMode.AtMost);
            sheetContainer.Measure(wSpec, hSpec);
            var cardHeight = Math.Min(sheetContainer.MeasuredHeight, maxHeight);

            var wordBox = getWordBox(span);
            var wordCenterX = wordBox is { } b
                ? (float)((b.Left + b.Right) * 0.5) - rootLoc[0]
                : innerLeft + areaWidth * 0.5f;

            var minLeft = innerLeft + Dp(12);
            var maxLeft = Math.Max(minLeft, areaRight - Dp(12) - cardWidth);
            var left = (int)Math.Clamp(wordCenterX - cardWidth * 0.5f, minLeft, maxLeft);
            var top = Math.Max(innerTop + Dp(12), subtitleTopLocal - Dp(10) - cardHeight);

            var lp = new LayoutParams(cardWidth, cardHeight, GravityFlags.Top | GravityFlags.Left)
            {
                LeftMargin = left,
                TopMargin = top
            };
            sheetContainer.LayoutParameters = lp;
        }
        else
        {
            var maxRatio = (int)MathF.Round(Height * Dimens.LookupCardMaxHeightRatio);
            var wordBox = getWordBox(span);
            var availableAboveCue = wordBox is { } b
                ? Math.Max(Dp(200), innerBottom - ((int)Math.Ceiling(b.Bottom) - rootLoc[1] + Dp(18)))
                : maxRatio;
            var maxHeight = Math.Clamp(Math.Min(maxRatio, availableAboveCue), Math.Min(Dp(200), areaHeight), areaHeight);

            var wSpec = MeasureSpec.MakeMeasureSpec(areaWidth, MeasureSpecMode.Exactly);
            var hSpec = MeasureSpec.MakeMeasureSpec(maxHeight, MeasureSpecMode.AtMost);
            sheetContainer.Measure(wSpec, hSpec);
            var cardHeight = Math.Min(Math.Max(sheetContainer.MeasuredHeight, Dp(200)), maxHeight);

            var lp = new LayoutParams(areaWidth, cardHeight, GravityFlags.Bottom | GravityFlags.Left)
            {
                LeftMargin = innerLeft,
                BottomMargin = PaddingBottom
            };
            sheetContainer.LayoutParameters = lp;
            onSheetHeightChanged(cardHeight + PaddingBottom);
        }
    }

    public override bool OnInterceptTouchEvent(MotionEvent? ev)
    {
        if (ev is null || !isOpen)
            return false;

        if (ev.ActionMasked == MotionEventActions.Down)
        {
            if (!IsInsideCard(ev))
            {
                outsideDown = true;
                outsideDownX = ev.RawX;
                outsideDownY = ev.RawY;
                outsideDownTime = ev.EventTime;
                return true;
            }
            outsideDown = false;
            draggingSheet = false;
            if (!isLandscape)
            {
                dragStartRawY = ev.RawY;
                velocity?.Recycle();
                velocity = VelocityTracker.Obtain();
                velocity?.AddMovement(ev);
            }
        }
        else if (ev.ActionMasked == MotionEventActions.Move && !isLandscape && !outsideDown)
        {
            velocity?.AddMovement(ev);
            var dy = ev.RawY - dragStartRawY;
            if (scroll.ScrollY <= 0 && dy > Dp(12))
            {
                draggingSheet = true;
                return true;
            }
        }
        return false;
    }

    public override bool OnTouchEvent(MotionEvent? ev)
    {
        if (ev is null || !isOpen)
            return false;

        if (outsideDown)
        {
            if (ev.ActionMasked == MotionEventActions.Up)
            {
                outsideDown = false;
                var dxDp = (ev.RawX - outsideDownX) / density;
                var dyDp = (ev.RawY - outsideDownY) / density;
                if (ev.EventTime - outsideDownTime < GestureOptions.HoldMs &&
                    dxDp * dxDp + dyDp * dyDp <= GestureOptions.DirectionLockDp * GestureOptions.DirectionLockDp)
                {
                    var loc = new int[2];
                    GetLocationInWindow(loc);
                    var winX = loc[0] + ev.GetX();
                    var winY = loc[1] + ev.GetY();
                    if (wordAt(winX, winY) is { } next)
                        onWordTap(next, ev.EventTime);
                    else
                        onDismiss();
                }
            }
            else if (ev.ActionMasked == MotionEventActions.Cancel)
            {
                outsideDown = false;
            }
            return true;
        }

        if (draggingSheet && !isLandscape)
        {
            velocity?.AddMovement(ev);
            switch (ev.ActionMasked)
            {
                case MotionEventActions.Move:
                    var dy = Math.Max(0, ev.RawY - dragStartRawY);
                    sheetContainer.TranslationY = dy;
                    break;
                case MotionEventActions.Up:
                case MotionEventActions.Cancel:
                    draggingSheet = false;
                    velocity?.ComputeCurrentVelocity(1000);
                    var vy = velocity?.YVelocity ?? 0;
                    velocity?.Recycle();
                    velocity = null;
                    if (ev.ActionMasked == MotionEventActions.Up &&
                        (sheetContainer.TranslationY > sheetContainer.Height * 0.25f || vy > 1000 * density))
                        onDismiss();
                    else
                        sheetContainer.Animate()!.TranslationY(0).SetDuration(140).Start();
                    break;
            }
            return true;
        }

        if (ev.ActionMasked == MotionEventActions.Down && !IsInsideCard(ev))
        {
            outsideDown = true;
            outsideDownX = ev.RawX;
            outsideDownY = ev.RawY;
            outsideDownTime = ev.EventTime;
            return true;
        }

        return true;
    }

    private bool IsInsideCard(MotionEvent ev)
    {
        var x = ev.GetX();
        var y = ev.GetY();
        return x >= sheetContainer.Left && x <= sheetContainer.Right &&
               y >= sheetContainer.Top && y <= sheetContainer.Bottom;
    }

    private int Dp(float value) => Dimens.Dp(Context!, value);

    private sealed class FirstDrawLogger(View target, Action onDraw) : Java.Lang.Object, ViewTreeObserver.IOnPreDrawListener
    {
        public bool OnPreDraw()
        {
            target.ViewTreeObserver?.RemoveOnPreDrawListener(this);
            onDraw();
            return true;
        }
    }
}
