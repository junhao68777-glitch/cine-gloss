using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Player.Translation;
using CineGloss.Presentation.Player.Translation.Trace;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player.Translate;

internal sealed class BatchRows : LinearLayout
{
    private readonly SegmentedControl filterControl;
    private readonly LinearLayout list;
    private readonly Dictionary<string, RowView> cache = new(StringComparer.Ordinal);
    private readonly HashSet<string> expandedKeys = new(StringComparer.Ordinal);
    private readonly Action<BatchFilter> onFilterChanged;

    public event Action<TraceTarget>? TraceRequested;
    public event Action<string>? RetryRequested;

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

    public void CollapseAll()
    {
        if (expandedKeys.Count == 0)
            return;
        expandedKeys.Clear();
        foreach (var row in cache.Values)
            row.SetExpanded(false);
    }

    public void Update(IReadOnlyList<BatchRowItem> rows, bool jobActive)
    {
        var activeKeys = new HashSet<string>(rows.Count, StringComparer.Ordinal);
        for (var i = 0; i < rows.Count; i++)
        {
            var item = rows[i];
            var key = RowKey(item);
            activeKeys.Add(key);
            if (!cache.TryGetValue(key, out var rowView))
            {
                rowView = new RowView(Context!, this, key);
                cache[key] = rowView;
            }
            rowView.Bind(item, expandedKeys.Contains(key), jobActive);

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
            if (list.GetChildAt(i) is RowView existing && !activeKeys.Contains(existing.RowKey))
            {
                list.RemoveViewAt(i);
                cache.Remove(existing.RowKey);
            }
        }
    }

    private void ToggleRow(string key, RowView view)
    {
        var expand = expandedKeys.Add(key);
        if (!expand)
            expandedKeys.Remove(key);
        view.SetExpanded(expand);
    }

    private static string RowKey(BatchRowItem item) => $"{item.Label}|{item.RangeText}";

    private sealed class RowView : LinearLayout
    {
        private readonly BatchRows owner;
        private readonly FrameLayout headerHost;
        private readonly TextView indexView;
        private readonly TextView rangeView;
        private readonly TextView subView;
        private readonly TextView chip;
        private readonly ImageView chevron;
        private readonly View progressTrack;
        private readonly View progressFill;
        private readonly LinearLayout body;
        private readonly WrappingRow stepsWrap;
        private readonly TextView noStepText;
        private readonly LinearLayout detailsHost;
        private readonly LinearLayout failuresHost;
        private readonly LinearLayout buttonsHost;

        private BatchRowItem? currentItem;
        private bool currentJobActive;
        private bool expanded;
        private string lastStyle = string.Empty;
        private bool lastCurrent;
        private string lastStepsSig = string.Empty;
        private string lastDetailsSig = string.Empty;
        private string lastFailuresSig = string.Empty;
        private string lastButtonsSig = string.Empty;

        public string RowKey { get; }

        public RowView(Context context, BatchRows owner, string rowKey) : base(context)
        {
            this.owner = owner;
            RowKey = rowKey;
            Orientation = Orientation.Vertical;
            ClipToOutline = true;

            headerHost = new FrameLayout(context) { Clickable = true, Focusable = true };
            var content = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            content.SetGravity(GravityFlags.CenterVertical);
            content.SetPadding(Dimens.Dp(context, 12), Dimens.Dp(context, 10), Dimens.Dp(context, 10), Dimens.Dp(context, 10));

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
            content.AddView(textCol, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));

            chip = new TextView(context);
            TextStyles.ApplyFont(chip, 11.5f, 600);
            chip.SetPadding(Dimens.Dp(context, 8), Dimens.Dp(context, 3), Dimens.Dp(context, 8), Dimens.Dp(context, 3));
            content.AddView(chip, new LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
            {
                LeftMargin = Dimens.Dp(context, 8)
            });

            chevron = new ImageView(context) { ImportantForAccessibility = ImportantForAccessibility.No };
            chevron.SetImageResource(Resource.Drawable.ic_chev);
            chevron.SetColorFilter(Palette.FaintText);
            content.AddView(chevron, new LayoutParams(Dimens.Dp(context, 14), Dimens.Dp(context, 14))
            {
                LeftMargin = Dimens.Dp(context, 6)
            });

            headerHost.AddView(content, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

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
            headerHost.AddView(progressTrack, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, barH, GravityFlags.Bottom));
            headerHost.AddView(progressFill, new FrameLayout.LayoutParams(0, barH, GravityFlags.Bottom | GravityFlags.Left));
            headerHost.Click += (_, _) => this.owner.ToggleRow(RowKey, this);
            AddView(headerHost, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

            body = new LinearLayout(context)
            {
                Orientation = Orientation.Vertical,
                Visibility = ViewStates.Gone
            };
            body.SetPadding(Dimens.Dp(context, 12), Dimens.Dp(context, 2), Dimens.Dp(context, 12), Dimens.Dp(context, 12));

            stepsWrap = new WrappingRow(context, 4);
            body.AddView(stepsWrap, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

            noStepText = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
            TextStyles.ApplyFont(noStepText, 12, 400);
            noStepText.Visibility = ViewStates.Gone;
            body.AddView(noStepText, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

            detailsHost = new LinearLayout(context) { Orientation = Orientation.Vertical, Visibility = ViewStates.Gone };
            body.AddView(detailsHost, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            {
                TopMargin = Dimens.Dp(context, 10)
            });

            failuresHost = new LinearLayout(context) { Orientation = Orientation.Vertical, Visibility = ViewStates.Gone };
            body.AddView(failuresHost, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            {
                TopMargin = Dimens.Dp(context, 10)
            });

            buttonsHost = new LinearLayout(context) { Orientation = Orientation.Vertical, Visibility = ViewStates.Gone };
            body.AddView(buttonsHost, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            {
                TopMargin = Dimens.Dp(context, 10)
            });

            AddView(body, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        }

        public void SetExpanded(bool value)
        {
            expanded = value;
            chevron.Rotation = value ? 90f : 0f;
            body.Visibility = value ? ViewStates.Visible : ViewStates.Gone;
            if (value && currentItem is { } item)
                BindBody(item, currentJobActive);
        }

        public void Bind(BatchRowItem item, bool isExpanded, bool jobActive)
        {
            currentItem = item;
            currentJobActive = jobActive;
            indexView.Text = item.Label.StartsWith('#') ? item.Label : $"#{item.Label.PadLeft(2, '0')}";
            rangeView.Text = item.RangeText;
            var sub = !string.IsNullOrEmpty(item.SubText) ? item.SubText : item.MetaText;
            if (subView.Text != sub)
                subView.Text = sub;
            subView.Visibility = string.IsNullOrEmpty(sub) ? ViewStates.Gone : ViewStates.Visible;
            if (chip.Text != item.StateText)
                chip.Text = item.StateText;
            headerHost.ContentDescription = $"{indexView.Text} {item.RangeText} {item.StateText}";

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
                    if (headerHost.Width > 0 && progressFill.LayoutParameters is FrameLayout.LayoutParams lp)
                    {
                        lp.Width = (int)Math.Round(headerHost.Width * Math.Clamp(ratio, 0, 1));
                        progressFill.LayoutParameters = lp;
                    }
                });
            }
            else
            {
                progressTrack.Visibility = ViewStates.Gone;
                progressFill.Visibility = ViewStates.Gone;
            }

            if (expanded != isExpanded)
            {
                expanded = isExpanded;
                chevron.Rotation = isExpanded ? 90f : 0f;
                body.Visibility = isExpanded ? ViewStates.Visible : ViewStates.Gone;
            }

            if (expanded)
                BindBody(item, jobActive);
        }

        private void BindBody(BatchRowItem item, bool jobActive)
        {
            // 1. Steps
            var stepsSig = item.Steps.Count == 0
                ? $"EMPTY|{item.SubText}|{item.MetaText}"
                : string.Join("|", item.Steps.Select(s => $"{s.Style}:{s.Text}"));
            if (stepsSig != lastStepsSig)
            {
                lastStepsSig = stepsSig;
                stepsWrap.RemoveAllViews();
                if (item.Steps.Count == 0)
                {
                    stepsWrap.Visibility = ViewStates.Gone;
                    var fallback = !string.IsNullOrEmpty(item.SubText) ? item.SubText : item.MetaText;
                    noStepText.Text = fallback;
                    noStepText.Visibility = string.IsNullOrEmpty(fallback) ? ViewStates.Gone : ViewStates.Visible;
                }
                else
                {
                    noStepText.Visibility = ViewStates.Gone;
                    stepsWrap.Visibility = ViewStates.Visible;
                    for (var i = 0; i < item.Steps.Count; i++)
                    {
                        if (i > 0)
                        {
                            var arrow = new TextView(Context!) { Text = "›" };
                            TextStyles.ApplyFont(arrow, 11, 500);
                            arrow.SetTextColor(Palette.FaintText);
                            arrow.SetPadding(Dimens.Dp(Context!, 2), Dimens.Dp(Context!, 2), Dimens.Dp(Context!, 2), Dimens.Dp(Context!, 2));
                            stepsWrap.AddView(arrow);
                        }
                        var step = item.Steps[i];
                        var (fg, bg) = step.Style switch
                        {
                            "ok" => (Palette.Success, Color.Argb(38, 60, 207, 127)),
                            "warn" => (Palette.Warning, Color.Argb(38, 242, 176, 64)),
                            "run" => (Palette.Accent, Palette.AccentSoft),
                            "bad" => (Palette.DangerText, Palette.DangerSurface),
                            _ => (Palette.SecondaryText, Palette.FillSecondary)
                        };
                        var pill = new TextView(Context!) { Text = step.Text };
                        TextStyles.ApplyFont(pill, 11, 500);
                        pill.SetTextColor(fg);
                        pill.Background = ControlHelpers.Shape(Context!, bg, 6);
                        pill.SetPadding(Dimens.Dp(Context!, 7), Dimens.Dp(Context!, 3), Dimens.Dp(Context!, 7), Dimens.Dp(Context!, 3));
                        stepsWrap.AddView(pill);
                    }
                }
            }

            // 2. Details
            var detailsSig = string.Join("|", item.Details.Select(d => $"{d.Label}={d.Value}"));
            if (detailsSig != lastDetailsSig)
            {
                lastDetailsSig = detailsSig;
                detailsHost.RemoveAllViews();
                detailsHost.Visibility = item.Details.Count > 0 ? ViewStates.Visible : ViewStates.Gone;
                for (var i = 0; i < item.Details.Count; i++)
                {
                    var d = item.Details[i];
                    var row = new LinearLayout(Context!) { Orientation = Orientation.Horizontal };
                    var label = ControlHelpers.Text(Context!, d.Label, TextRole.FaintCaption);
                    TextStyles.ApplyFont(label, 12, 400);
                    label.SetTextColor(Palette.FaintText);
                    row.AddView(label, new LayoutParams(Dimens.Dp(Context!, 56), ViewGroup.LayoutParams.WrapContent));
                    var value = ControlHelpers.Text(Context!, d.Value, TextRole.FaintCaption);
                    TextStyles.ApplyFont(value, 12, 400);
                    value.SetTextColor(Palette.SecondaryText);
                    row.AddView(value, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
                    detailsHost.AddView(row, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
                    {
                        TopMargin = i > 0 ? Dimens.Dp(Context!, 4) : 0
                    });
                }
            }

            // 3. Failure lines
            var failuresSig = string.Join("\n", item.FailureLines);
            if (failuresSig != lastFailuresSig)
            {
                lastFailuresSig = failuresSig;
                failuresHost.RemoveAllViews();
                failuresHost.Visibility = item.FailureLines.Count > 0 ? ViewStates.Visible : ViewStates.Gone;
                for (var i = 0; i < item.FailureLines.Count; i++)
                {
                    var line = ControlHelpers.Text(Context!, item.FailureLines[i], TextRole.FaintCaption);
                    TextStyles.ApplyFont(line, 12, 400);
                    line.SetTextColor(Palette.DangerText);
                    line.SetLineSpacing(0, 1.35f);
                    failuresHost.AddView(line, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
                    {
                        TopMargin = i > 0 ? Dimens.Dp(Context!, 2) : 0
                    });
                }
            }

            // 4. Buttons
            var isCachedList = item.StateText == "缓存" || item.TraceLinks.Count > 1;
            var buttonsSig = $"{isCachedList}|{item.CanRetry}|{jobActive}|{string.Join(",", item.TraceLinks.Select(l => $"{l.Text}:{string.Join("-", l.AttemptIds)}"))}";
            if (buttonsSig != lastButtonsSig)
            {
                lastButtonsSig = buttonsSig;
                buttonsHost.RemoveAllViews();
                if (isCachedList)
                {
                    buttonsHost.Visibility = item.TraceLinks.Count > 0 ? ViewStates.Visible : ViewStates.Gone;
                    for (var i = 0; i < item.TraceLinks.Count; i++)
                    {
                        var link = item.TraceLinks[i];
                        var btn = CreateActionButton(link.Text, ButtonTone.Secondary, () =>
                            owner.TraceRequested?.Invoke(new TraceTarget(link.AttemptIds)));
                        buttonsHost.AddView(btn, new LayoutParams(ViewGroup.LayoutParams.WrapContent, Dimens.Dp(Context!, 34))
                        {
                            TopMargin = i > 0 ? Dimens.Dp(Context!, 6) : 0
                        });
                    }
                }
                else if (item.TraceLinks.Count == 1 || item.CanRetry)
                {
                    buttonsHost.Visibility = ViewStates.Visible;
                    var row = new LinearLayout(Context!) { Orientation = Orientation.Horizontal };
                    if (item.TraceLinks.Count == 1)
                    {
                        var link = item.TraceLinks[0];
                        var traceBtn = CreateActionButton(link.Text, ButtonTone.Secondary, () =>
                            owner.TraceRequested?.Invoke(new TraceTarget(link.AttemptIds)));
                        row.AddView(traceBtn, new LayoutParams(ViewGroup.LayoutParams.WrapContent, Dimens.Dp(Context!, 34)));
                    }
                    if (item.CanRetry)
                    {
                        var rawLabel = item.Label.TrimStart('#');
                        var retryBtn = CreateActionButton("重试此批", ButtonTone.Accent, () =>
                            owner.RetryRequested?.Invoke(rawLabel));
                        retryBtn.Enabled = !jobActive;
                        retryBtn.Alpha = jobActive ? 0.4f : 1f;
                        row.AddView(retryBtn, new LayoutParams(ViewGroup.LayoutParams.WrapContent, Dimens.Dp(Context!, 34))
                        {
                            LeftMargin = item.TraceLinks.Count == 1 ? Dimens.Dp(Context!, 8) : 0
                        });
                    }
                    buttonsHost.AddView(row);
                }
                else
                {
                    buttonsHost.Visibility = ViewStates.Gone;
                }
            }
        }

        private PillButton CreateActionButton(string text, ButtonTone tone, Action onClick)
        {
            var btn = new PillButton(Context!)
            {
                Label = text,
                Tone = tone,
                Compact = true
            };
            btn.Click += (_, _) => onClick();
            return btn;
        }
    }
}
