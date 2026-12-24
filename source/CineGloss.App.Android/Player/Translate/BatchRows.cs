using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Player.Translation;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player.Translate;

internal sealed class BatchRows : LinearLayout
{
    private readonly SegmentedControl filterControl;
    private readonly LinearLayout list;
    private readonly Dictionary<string, RowView> cache = new(StringComparer.Ordinal);
    private readonly Action<BatchFilter> onFilterChanged;

    public BatchRows(Context context, Action<BatchFilter> onFilterChanged) : base(context)
    {
        this.onFilterChanged = onFilterChanged;
        Orientation = Orientation.Vertical;

        var header = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        header.SetGravity(GravityFlags.CenterVertical);
        var title = new TextView(context) { Text = "批次" };
        TextStyles.ApplyFont(title, 16, 700);
        title.SetTextColor(Palette.White);
        header.AddView(title, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));

        filterControl = new SegmentedControl(context);
        filterControl.SetOptions(["全部", "进行中", "失败", "已完成"], 0);
        filterControl.SelectionChanged += (_, index) => this.onFilterChanged(index switch
        {
            1 => BatchFilter.Active,
            2 => BatchFilter.Failed,
            3 => BatchFilter.Done,
            _ => BatchFilter.All
        });
        header.AddView(filterControl, new LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent));
        AddView(header, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            BottomMargin = Dimens.Dp(context, 10)
        });

        list = new LinearLayout(context) { Orientation = Orientation.Vertical };
        AddView(list, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
    }

    public void Update(IReadOnlyList<BatchRowItem> rows)
    {
        var activeLabels = new HashSet<string>(rows.Count, StringComparer.Ordinal);
        for (var i = 0; i < rows.Count; i++)
        {
            var item = rows[i];
            activeLabels.Add(item.Label);
            if (!cache.TryGetValue(item.Label, out var rowView))
            {
                rowView = new RowView(Context!);
                cache[item.Label] = rowView;
            }
            rowView.Bind(item);

            if (list.IndexOfChild(rowView) != i)
            {
                if (rowView.Parent is ViewGroup parent)
                    parent.RemoveView(rowView);
                list.AddView(rowView, Math.Min(i, list.ChildCount), new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
                {
                    TopMargin = i > 0 ? Dimens.Dp(Context!, 6) : 0
                });
            }
            else if (rowView.LayoutParameters is LayoutParams lp)
            {
                var targetTop = i > 0 ? Dimens.Dp(Context!, 6) : 0;
                if (lp.TopMargin != targetTop)
                {
                    lp.TopMargin = targetTop;
                    rowView.LayoutParameters = lp;
                }
            }
        }

        for (var i = list.ChildCount - 1; i >= 0; i--)
        {
            if (list.GetChildAt(i) is RowView existing && !activeLabels.Contains(existing.Label))
            {
                list.RemoveViewAt(i);
                cache.Remove(existing.Label);
            }
        }
    }

    private sealed class RowView : FrameLayout
    {
        private readonly TextView indexView;
        private readonly TextView rangeView;
        private readonly TextView subView;
        private readonly TextView chip;
        private readonly View progressTrack;
        private readonly View progressFill;
        private string lastStyle = string.Empty;
        private bool lastCurrent;

        public string Label { get; private set; } = string.Empty;

        public RowView(Context context) : base(context)
        {
            var content = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            content.SetGravity(GravityFlags.CenterVertical);
            content.SetPadding(Dimens.Dp(context, 12), Dimens.Dp(context, 10), Dimens.Dp(context, 12), Dimens.Dp(context, 10));

            indexView = new TextView(context) { Typeface = Typeface.Monospace };
            TextStyles.ApplyFont(indexView, 12, 500);
            indexView.SetTextColor(Palette.FaintText);
            content.AddView(indexView, new LayoutParams(Dimens.Dp(context, 38), ViewGroup.LayoutParams.WrapContent));

            var textCol = new LinearLayout(context) { Orientation = Orientation.Vertical };
            rangeView = ControlHelpers.Text(context, string.Empty, TextRole.BodyStrong);
            TextStyles.ApplyFont(rangeView, 13.5f, 600);
            rangeView.SetTextColor(Palette.Text);
            subView = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
            TextStyles.ApplyFont(subView, 11.5f, 400);
            textCol.AddView(rangeView);
            textCol.AddView(subView, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            {
                TopMargin = Dimens.Dp(context, 1)
            });
            content.AddView(textCol, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));

            chip = new TextView(context);
            TextStyles.ApplyFont(chip, 11.5f, 600);
            chip.SetPadding(Dimens.Dp(context, 8), Dimens.Dp(context, 3), Dimens.Dp(context, 8), Dimens.Dp(context, 3));
            content.AddView(chip, new LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
            {
                LeftMargin = Dimens.Dp(context, 8)
            });

            AddView(content, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

            progressTrack = new View(context)
            {
                Background = new ColorDrawable(Palette.FillSecondary),
                Visibility = ViewStates.Gone
            };
            progressFill = new View(context)
            {
                Background = new ColorDrawable(Palette.Accent),
                Visibility = ViewStates.Gone
            };
            var barH = Dimens.Dp(context, 2);
            AddView(progressTrack, new LayoutParams(ViewGroup.LayoutParams.MatchParent, barH, GravityFlags.Bottom));
            AddView(progressFill, new LayoutParams(0, barH, GravityFlags.Bottom | GravityFlags.Left));
            ClipToOutline = true;
        }

        public void Bind(BatchRowItem item)
        {
            Label = item.Label;
            indexView.Text = item.Label.StartsWith('#') ? item.Label : $"#{item.Label.PadLeft(2, '0')}";
            rangeView.Text = item.RangeText;
            var sub = !string.IsNullOrEmpty(item.SubText) ? item.SubText : item.MetaText;
            subView.Text = sub;
            subView.Visibility = string.IsNullOrEmpty(sub) ? ViewStates.Gone : ViewStates.Visible;
            chip.Text = item.StateText;

            if (lastCurrent != item.IsCurrent || Background is null)
            {
                lastCurrent = item.IsCurrent;
                var bg = ControlHelpers.Shape(Context!, Palette.Fill, 12);
                if (item.IsCurrent)
                    bg.SetStroke(Dimens.Dp(Context!, 1), Palette.Accent);
                Background = bg;
            }

            if (lastStyle != item.StateStyle)
            {
                lastStyle = item.StateStyle;
                var (fg, bgColor) = item.StateStyle switch
                {
                    "ok" => (Palette.Success, Color.Argb(38, 60, 207, 127)),
                    "run" => (Palette.Accent, Palette.AccentSoft),
                    "warn" => (Palette.Warning, Color.Argb(38, 242, 176, 64)),
                    "bad" => (Palette.DangerText, Palette.DangerSurface),
                    _ => (Palette.SecondaryText, Palette.FillSecondary)
                };
                chip.SetTextColor(fg);
                chip.Background = ControlHelpers.Shape(Context!, bgColor, 999);
            }

            if (item.Progress is { } ratio)
            {
                progressTrack.Visibility = ViewStates.Visible;
                progressFill.Visibility = ViewStates.Visible;
                progressFill.Post(() =>
                {
                    if (Width > 0 && progressFill.LayoutParameters is LayoutParams lp)
                    {
                        lp.Width = (int)Math.Round(Width * Math.Clamp(ratio, 0, 1));
                        progressFill.LayoutParameters = lp;
                    }
                });
            }
            else
            {
                progressTrack.Visibility = ViewStates.Gone;
                progressFill.Visibility = ViewStates.Gone;
            }
        }
    }
}
