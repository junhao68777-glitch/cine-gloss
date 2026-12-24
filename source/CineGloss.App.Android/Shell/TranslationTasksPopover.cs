using Android.Content;
using Android.Text;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Player.Translation;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Shell;

internal sealed class TranslationTasksPopover : FrameLayout
{
    private readonly LinearLayout card;
    private readonly LinearLayout list;
    private readonly Dictionary<TranslationJobKey, RowHolder> rows = [];
    private readonly Action<TranslationJobKey> onOpenJob;
    private readonly Action onDismiss;
    private bool tablet;
    private int topMarginPx;

    public TranslationTasksPopover(Context context, Action<TranslationJobKey> onOpenJob, Action onDismiss) : base(context)
    {
        this.onOpenJob = onOpenJob;
        this.onDismiss = onDismiss;
        Clickable = true;
        Visibility = ViewStates.Gone;
        Click += (_, _) => onDismiss();

        card = new LinearLayout(context)
        {
            Orientation = Orientation.Vertical,
            Clickable = true,
            Elevation = Dp(16)
        };
        var bg = ControlHelpers.Shape(context, Palette.MenuBackground, 16);
        bg.SetStroke(Dp(Dimens.Hairline), Palette.Divider);
        card.Background = bg;
        card.SetPadding(Dp(16), Dp(14), Dp(16), Dp(14));

        var heading = ControlHelpers.Text(context, "后台翻译任务", TextRole.BodyStrong);
        TextStyles.ApplyFont(heading, 14.5f, 700);
        heading.SetTextColor(Palette.White);
        card.AddView(heading);

        list = new LinearLayout(context) { Orientation = Orientation.Vertical };
        card.AddView(list, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dp(10)
        });

        var divider = new View(context);
        divider.SetBackgroundColor(Palette.Divider);
        card.AddView(divider, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(Dimens.Hairline))
        {
            TopMargin = Dp(12), BottomMargin = Dp(10)
        });

        var hint = ControlHelpers.Text(context, "锁屏或切到别的应用后继续翻译；从最近任务里划掉时停止，下次启动不自动继续", TextRole.FaintCaption);
        TextStyles.ApplyFont(hint, 11.5f, 400);
        hint.SetLineSpacing(0, 1.35f);
        card.AddView(hint);

        AddView(card);
        ApplyCardLayout();
    }

    public bool IsOpen => Visibility == ViewStates.Visible;

    public void SetLayout(bool isTablet, int topMargin)
    {
        if (tablet == isTablet && topMarginPx == topMargin)
            return;
        tablet = isTablet;
        topMarginPx = topMargin;
        ApplyCardLayout();
    }

    public void Show(IReadOnlyList<QueueRowItem> items)
    {
        if (items.Count == 0)
        {
            Hide();
            return;
        }
        Update(items);
        Visibility = ViewStates.Visible;
        BringToFront();
    }

    public void Hide()
    {
        Visibility = ViewStates.Gone;
    }

    public void Update(IReadOnlyList<QueueRowItem> items)
    {
        if (items.Count == 0)
        {
            rows.Clear();
            list.RemoveAllViews();
            if (IsOpen)
                onDismiss();
            return;
        }

        var active = new HashSet<TranslationJobKey>(items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            active.Add(item.Key);
            if (!rows.TryGetValue(item.Key, out var holder))
            {
                holder = new RowHolder(Context!, key =>
                {
                    onDismiss();
                    onOpenJob(key);
                });
                rows[item.Key] = holder;
            }
            holder.Bind(item);

            if (list.IndexOfChild(holder.Root) != i)
            {
                if (holder.Root.Parent is ViewGroup parent)
                    parent.RemoveView(holder.Root);
                list.AddView(holder.Root, Math.Min(i, list.ChildCount),
                    new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
                    {
                        TopMargin = i > 0 ? Dp(12) : 0
                    });
            }
            else if (holder.Root.LayoutParameters is LinearLayout.LayoutParams lp)
            {
                var top = i > 0 ? Dp(12) : 0;
                if (lp.TopMargin != top)
                {
                    lp.TopMargin = top;
                    holder.Root.LayoutParameters = lp;
                }
            }
        }

        for (var i = list.ChildCount - 1; i >= 0; i--)
        {
            if (list.GetChildAt(i) is View child && child.Tag is RowTag tag && !active.Contains(tag.Key))
            {
                list.RemoveViewAt(i);
                rows.Remove(tag.Key);
            }
        }
    }

    private void ApplyCardLayout()
    {
        var lp = tablet
            ? new LayoutParams(Dp(380), ViewGroup.LayoutParams.WrapContent, GravityFlags.Top | GravityFlags.Right)
            {
                RightMargin = Dp(Dimens.TabletPageMargin),
                TopMargin = topMarginPx
            }
            : new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, GravityFlags.Top)
            {
                LeftMargin = Dp(12),
                RightMargin = Dp(12),
                TopMargin = topMarginPx
            };
        card.LayoutParameters = lp;
    }

    private int Dp(float value) => Dimens.Dp(Context!, value);

    private sealed class RowTag(TranslationJobKey key) : Java.Lang.Object
    {
        public TranslationJobKey Key { get; } = key;
    }

    private sealed class RowHolder
    {
        private readonly TextView title;
        private readonly TextView track;
        private readonly TextView status;
        private readonly View fill;
        private double maxProgress;
        private TranslationJobKey currentKey;

        public LinearLayout Root { get; }

        public RowHolder(Context context, Action<TranslationJobKey> onClick)
        {
            Root = new LinearLayout(context)
            {
                Orientation = Orientation.Vertical,
                Clickable = true,
                Focusable = true
            };
            ControlHelpers.AddPressFeedback(Root);
            Root.Click += (_, _) => onClick(currentKey);

            var top = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            top.SetGravity(GravityFlags.CenterVertical);
            title = ControlHelpers.Text(context, string.Empty, TextRole.BodyStrong);
            TextStyles.ApplyFont(title, 13, 600);
            title.SetTextColor(Palette.White);
            title.SetSingleLine(true);
            title.Ellipsize = TextUtils.TruncateAt.End;
            top.AddView(title, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));

            track = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
            TextStyles.ApplyFont(track, 11, 400);
            track.SetSingleLine(true);
            track.Ellipsize = TextUtils.TruncateAt.End;
            top.AddView(track, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
            {
                LeftMargin = Dimens.Dp(context, 8)
            });
            Root.AddView(top);

            status = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
            TextStyles.ApplyFont(status, 11.5f, 400);
            status.SetTextColor(Palette.SecondaryText);
            Root.AddView(status, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            {
                TopMargin = Dimens.Dp(context, 3)
            });

            var barTrack = new FrameLayout(context)
            {
                Background = ControlHelpers.Shape(context, Palette.FillSecondary, 999)
            };
            fill = new View(context)
            {
                Background = ControlHelpers.Shape(context, Palette.Accent, 999)
            };
            barTrack.AddView(fill, new FrameLayout.LayoutParams(0, Dimens.Dp(context, 3)));
            Root.AddView(barTrack, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dimens.Dp(context, 3))
            {
                TopMargin = Dimens.Dp(context, 6)
            });
        }

        public void Bind(QueueRowItem item)
        {
            currentKey = item.Key;
            Root.Tag = new RowTag(item.Key);
            title.Text = item.Title;
            track.Text = item.TrackLabel;
            status.Text = item.StatusText;
            var isWaiting = item.StatusText.StartsWith("等待", StringComparison.Ordinal);
            fill.Background = ControlHelpers.Shape(fill.Context!, isWaiting ? Palette.Warning : Palette.Accent, 999);
            maxProgress = Math.Max(maxProgress, Math.Clamp(item.Progress, 0, 1));
            fill.Post(() =>
            {
                if (fill.Parent is View parent && parent.Width > 0 && fill.LayoutParameters is FrameLayout.LayoutParams lp)
                {
                    lp.Width = (int)Math.Round(parent.Width * maxProgress);
                    fill.LayoutParameters = lp;
                }
            });
        }
    }
}
