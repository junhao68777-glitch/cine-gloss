using System.Globalization;
using Android.Content;
using Android.Graphics;
using Android.Text;
using Android.Text.Style;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Translation;
using CineGloss.Presentation.Player.Translation.Trace;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player.Translate.Trace;

internal sealed class TraceCompareTab : LinearLayout
{
    private readonly LinearLayout batchHost;
    private readonly LinearLayout seriesHost;
    private readonly LinearLayout partsGrid;
    private readonly FrameLayout partBodyHost;
    private readonly SegmentedControl filterSwitch;
    private readonly TextView refTableNote;
    private readonly LinearLayout beforeHost;
    private readonly TextView itemsGroupLabel;
    private readonly LinearLayout cueRowsHost;
    private readonly PillButton showAllButton;
    private readonly LinearLayout afterHost;
    private readonly Action<TracePartKey?> onOpenPart;
    private readonly Action<CueFilter> onFilter;
    private readonly Action onToggleBefore;
    private readonly Action onToggleAfter;
    private readonly Action onShowAll;
    private bool spoilerRevealed;
    private bool wideParts;
    private bool syncingFilter;

    public TraceCompareTab(
        Context context,
        Action<TracePartKey?> onOpenPart,
        Action<CueFilter> onFilter,
        Action onToggleBefore,
        Action onToggleAfter,
        Action onShowAll) : base(context)
    {
        this.onOpenPart = onOpenPart;
        this.onFilter = onFilter;
        this.onToggleBefore = onToggleBefore;
        this.onToggleAfter = onToggleAfter;
        this.onShowAll = onShowAll;
        Orientation = Orientation.Vertical;

        seriesHost = new LinearLayout(context) { Orientation = Orientation.Vertical, Visibility = ViewStates.Gone };
        AddView(seriesHost, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        batchHost = new LinearLayout(context) { Orientation = Orientation.Vertical };

        // Request parts section
        var partsHeader = ControlHelpers.Text(context, "请求里除了字幕还有什么", TextRole.FaintCaption);
        TextStyles.ApplyFont(partsHeader, 12, 600);
        batchHost.AddView(partsHeader, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            BottomMargin = Dp(8)
        });
        partsGrid = new LinearLayout(context) { Orientation = Orientation.Vertical };
        batchHost.AddView(partsGrid, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        var partBg = ControlHelpers.Shape(context, Palette.Fill, 12);
        partBg.SetStroke(Dp(Dimens.Hairline), Palette.Divider);
        partBodyHost = new FrameLayout(context)
        {
            Background = partBg,
            Visibility = ViewStates.Gone
        };
        partBodyHost.SetPadding(Dp(12), Dp(10), Dp(12), Dp(10));
        batchHost.AddView(partBodyHost, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dp(8)
        });

        // Filter bar (horizontally scrollable on phone)
        var filterScroll = new HorizontalScrollView(context) { HorizontalScrollBarEnabled = false };
        filterSwitch = new SegmentedControl(context);
        filterSwitch.SelectionChanged += (_, idx) =>
        {
            if (syncingFilter)
                return;
            this.onFilter(idx switch
            {
                1 => CueFilter.Attention,
                2 => CueFilter.Glosses,
                3 => CueFilter.Official,
                4 => CueFilter.Own,
                5 => CueFilter.Unmarked,
                _ => CueFilter.All
            });
        };
        filterScroll.AddView(filterSwitch);
        batchHost.AddView(filterScroll, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dp(14)
        });

        refTableNote = ControlHelpers.Text(context, RequestTraceViewModel.ReferenceTableNote, TextRole.FaintCaption);
        TextStyles.ApplyFont(refTableNote, 11.5f, 400);
        refTableNote.Visibility = ViewStates.Gone;
        batchHost.AddView(refTableNote, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dp(6)
        });

        beforeHost = new LinearLayout(context) { Orientation = Orientation.Vertical };
        batchHost.AddView(beforeHost, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dp(10)
        });

        itemsGroupLabel = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
        TextStyles.ApplyFont(itemsGroupLabel, 11.5f, 700);
        batchHost.AddView(itemsGroupLabel, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dp(10), BottomMargin = Dp(6)
        });

        cueRowsHost = new LinearLayout(context) { Orientation = Orientation.Vertical };
        batchHost.AddView(cueRowsHost, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        showAllButton = new PillButton(context)
        {
            Tone = ButtonTone.Secondary,
            Compact = true,
            Visibility = ViewStates.Gone
        };
        showAllButton.Click += (_, _) => this.onShowAll();
        batchHost.AddView(showAllButton, new LayoutParams(ViewGroup.LayoutParams.WrapContent, Dp(36))
        {
            TopMargin = Dp(10), Gravity = GravityFlags.CenterHorizontal
        });

        afterHost = new LinearLayout(context) { Orientation = Orientation.Vertical };
        batchHost.AddView(afterHost, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dp(10)
        });

        AddView(batchHost, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
    }

    public void ResetSpoiler() => spoilerRevealed = false;

    public void SetWideParts(bool wide) => wideParts = wide;

    public void Bind(RequestTraceViewModel vm)
    {
        if (vm.IsSeries)
        {
            batchHost.Visibility = ViewStates.Gone;
            seriesHost.Visibility = ViewStates.Visible;
            BindSeries(vm.SeriesResult);
            return;
        }

        seriesHost.Visibility = ViewStates.Gone;
        batchHost.Visibility = ViewStates.Visible;
        BindParts(vm);
        BindOpenPart(vm);

        syncingFilter = true;
        try
        {
            string[] options = vm.HasReference
                ? ["全部", vm.AttentionLabel, "有本句释义", vm.OfficialLabel, vm.OwnLabel, vm.UnmarkedLabel]
                : ["全部", vm.AttentionLabel, "有本句释义"];
            var idx = vm.Filter switch
            {
                CueFilter.Attention => 1,
                CueFilter.Glosses => 2,
                CueFilter.Official => 3,
                CueFilter.Own => 4,
                CueFilter.Unmarked => 5,
                _ => 0
            };
            filterSwitch.SetOptions(options, Math.Min(idx, options.Length - 1));
        }
        finally { syncingFilter = false; }

        refTableNote.Visibility = vm.HasReference ? ViewStates.Visible : ViewStates.Gone;
        BindCues(vm);
    }

    public void BindPartsAndBody(RequestTraceViewModel vm)
    {
        BindParts(vm);
        BindOpenPart(vm);
    }

    public void BindCues(RequestTraceViewModel vm)
    {
        beforeHost.RemoveAllViews();
        if (vm.BeforeRows.Count > 0)
        {
            beforeHost.AddView(BuildContextToggle(vm.BeforeLabel, vm.BeforeOpen, onToggleBefore));
            if (vm.BeforeOpen)
            {
                foreach (var row in vm.BeforeRows)
                    beforeHost.AddView(BuildCueRow(row), MarginTop(6));
            }
        }

        itemsGroupLabel.Text = vm.ItemsGroupLabel;
        itemsGroupLabel.Visibility = string.IsNullOrEmpty(vm.ItemsGroupLabel) ? ViewStates.Gone : ViewStates.Visible;

        cueRowsHost.RemoveAllViews();
        for (var i = 0; i < vm.VisibleRows.Count; i++)
            cueRowsHost.AddView(BuildCueRow(vm.VisibleRows[i]), MarginTop(i > 0 ? 6 : 0));

        if (vm.HiddenCount > 0)
        {
            showAllButton.Label = string.Create(CultureInfo.InvariantCulture, $"显示其余 {vm.HiddenCount} 条");
            showAllButton.Visibility = ViewStates.Visible;
        }
        else
        {
            showAllButton.Visibility = ViewStates.Gone;
        }

        afterHost.RemoveAllViews();
        if (vm.AfterRows.Count > 0)
        {
            afterHost.AddView(BuildContextToggle(vm.AfterLabel, vm.AfterOpen, onToggleAfter));
            if (vm.AfterOpen)
            {
                foreach (var row in vm.AfterRows)
                    afterHost.AddView(BuildCueRow(row), MarginTop(6));
            }
        }
    }

    private void BindParts(RequestTraceViewModel vm)
    {
        partsGrid.RemoveAllViews();
        var cols = wideParts ? 4 : 2;
        var gap = Dp(8);
        LinearLayout? rowLayout = null;
        for (var i = 0; i < vm.RequestParts.Count; i++)
        {
            if (i % cols == 0)
            {
                rowLayout = new LinearLayout(Context!) { Orientation = Orientation.Horizontal };
                partsGrid.AddView(rowLayout, MarginTop(i > 0 ? 8 : 0));
            }
            var part = vm.RequestParts[i];
            var isOpen = vm.OpenPart == part.Key;
            var card = new LinearLayout(Context!)
            {
                Orientation = Orientation.Vertical,
                Clickable = part.Enabled,
                Focusable = part.Enabled,
                Alpha = part.Enabled ? 1f : 0.45f
            };
            var bg = ControlHelpers.Shape(Context!, isOpen ? Palette.FillSecondary : Palette.Fill, 12);
            if (part.Key == TracePartKey.Reference)
                bg.SetStroke(Dp(1.2f), Palette.RefAccent);
            else if (isOpen)
                bg.SetStroke(Dp(1.2f), Palette.Accent);
            card.Background = bg;
            card.SetPadding(Dp(12), Dp(10), Dp(12), Dp(10));

            var title = ControlHelpers.Text(Context!, part.Title, TextRole.BodyStrong);
            TextStyles.ApplyFont(title, 13, 600);
            title.SetTextColor(part.Enabled ? Palette.Text : Palette.FaintText);
            card.AddView(title);
            var note = ControlHelpers.Text(Context!, part.Note, TextRole.FaintCaption);
            TextStyles.ApplyFont(note, 11.5f, 400);
            note.SetSingleLine(true);
            note.Ellipsize = TextUtils.TruncateAt.End;
            card.AddView(note, MarginTop(2));

            if (part.Enabled)
            {
                var key = part.Key;
                card.Click += (_, _) => onOpenPart(vm.OpenPart == key ? null : key);
            }
            rowLayout!.AddView(card, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
            {
                LeftMargin = i % cols > 0 ? gap : 0
            });
        }
        // Pad last row
        var rem = vm.RequestParts.Count % cols;
        if (rem != 0 && rowLayout is not null)
        {
            for (var p = rem; p < cols; p++)
                rowLayout.AddView(new View(Context!), new LayoutParams(0, 1, 1f) { LeftMargin = gap });
        }
    }

    private void BindOpenPart(RequestTraceViewModel vm)
    {
        partBodyHost.RemoveAllViews();
        if (vm.OpenPart is not { } key)
        {
            partBodyHost.Visibility = ViewStates.Gone;
            return;
        }

        View? content = key switch
        {
            TracePartKey.System => BuildMonoText(vm.SystemPrompt),
            TracePartKey.Background => BuildSpoilerView(vm.Background, "由“剧集背景”请求生成，整部剧共用；可能含剧情，点一下显示。"),
            TracePartKey.Glossary => BuildGlossaryView(vm.Glossary, "模型遇到这些原文时使用对照的译名。"),
            TracePartKey.Reference => BuildReferencePart(vm.ReferenceLines),
            TracePartKey.Json => BuildParamsView(vm.Params),
            _ => null
        };

        if (content is null)
        {
            partBodyHost.Visibility = ViewStates.Gone;
            return;
        }
        partBodyHost.AddView(content);
        partBodyHost.Visibility = ViewStates.Visible;
    }

    private TextView BuildMonoText(string text)
    {
        var tv = new TextView(Context!) { Text = text, Typeface = Typeface.Monospace };
        TextStyles.ApplyFont(tv, 11.5f, 400);
        tv.SetTextColor(Palette.SecondaryText);
        tv.SetLineSpacing(0, 1.4f);
        tv.SetTextIsSelectable(true);
        return tv;
    }

    private View BuildSpoilerView(string? background, string note)
    {
        var col = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
        var tv = new TextView(Context!) { Clickable = !string.IsNullOrEmpty(background), Focusable = !string.IsNullOrEmpty(background) };
        TextStyles.ApplyFont(tv, 12.5f, 400);
        tv.SetLineSpacing(0, 1.4f);
        tv.SetPadding(Dp(10), Dp(8), Dp(10), Dp(8));
        tv.Background = ControlHelpers.Shape(Context!, Palette.FillSecondary, 8);

        void Sync()
        {
            if (string.IsNullOrEmpty(background))
            {
                tv.Text = "暂无剧情背景";
                tv.SetTextColor(Palette.FaintText);
                tv.SetRenderEffect(null);
            }
            else
            {
                tv.Text = background;
                if (spoilerRevealed)
                {
                    tv.SetTextColor(Palette.SecondaryText);
                    tv.SetRenderEffect(null);
                }
                else
                {
                    tv.SetTextColor(Palette.FaintText);
                    var r = Dimens.DpF(Context!, 6);
                    tv.SetRenderEffect(RenderEffect.CreateBlurEffect(r, r, Shader.TileMode.Decal!));
                }
            }
        }
        Sync();
        tv.Click += (_, _) =>
        {
            if (string.IsNullOrEmpty(background))
                return;
            spoilerRevealed = !spoilerRevealed;
            Sync();
        };
        col.AddView(tv);
        var hint = ControlHelpers.Text(Context!, note, TextRole.FaintCaption);
        TextStyles.ApplyFont(hint, 11.5f, 400);
        col.AddView(hint, MarginTop(6));
        return col;
    }

    private View BuildGlossaryView(IReadOnlyList<GlossaryEntry> entries, string? note)
    {
        var col = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
        if (entries.Count == 0)
        {
            col.AddView(ControlHelpers.Text(Context!, "暂无对照表", TextRole.FaintCaption));
            return col;
        }
        var wrap = new WrappingRow(Context!, 6);
        foreach (var entry in entries)
        {
            var sb = new SpannableStringBuilder($"{entry.Source}  {entry.Target}");
            sb.SetSpan(new ForegroundColorSpan(Palette.FaintText), 0, entry.Source.Length, SpanTypes.ExclusiveExclusive);
            sb.SetSpan(new ForegroundColorSpan(Palette.Text), entry.Source.Length, sb.Length(), SpanTypes.ExclusiveExclusive);
            var chip = new TextView(Context!);
            TextStyles.ApplyFont(chip, 11.5f, 500);
            chip.SetText(sb, TextView.BufferType.Spannable);
            chip.Background = ControlHelpers.Shape(Context!, Palette.FillSecondary, 8);
            chip.SetPadding(Dp(9), Dp(4), Dp(9), Dp(4));
            wrap.AddView(chip);
        }
        col.AddView(wrap);
        if (!string.IsNullOrEmpty(note))
        {
            var hint = ControlHelpers.Text(Context!, note, TextRole.FaintCaption);
            TextStyles.ApplyFont(hint, 11.5f, 400);
            col.AddView(hint, MarginTop(8));
        }
        return col;
    }

    private View BuildReferencePart(IReadOnlyList<(string Rid, string Text)> lines)
    {
        var col = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
        foreach (var (rid, text) in lines)
            col.AddView(BuildReferenceLine(rid, text), MarginTop(col.ChildCount > 0 ? 4 : 0));
        var hint = ControlHelpers.Text(Context!, RequestTraceViewModel.ReferencePartNote, TextRole.FaintCaption);
        TextStyles.ApplyFont(hint, 11.5f, 400);
        col.AddView(hint, MarginTop(6));
        return col;
    }

    private View BuildReferenceLine(string rid, string text)
    {
        var row = new LinearLayout(Context!) { Orientation = Orientation.Horizontal };
        var idView = new TextView(Context!) { Text = rid, Typeface = Typeface.Monospace };
        TextStyles.ApplyFont(idView, 11, 600);
        idView.SetTextColor(Palette.RefAccent);
        row.AddView(idView, new LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
        {
            RightMargin = Dp(6)
        });
        var body = ControlHelpers.Text(Context!, text, TextRole.FaintCaption);
        TextStyles.ApplyFont(body, 12, 400);
        body.SetTextColor(Palette.SecondaryText);
        row.AddView(body, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        return row;
    }

    private View BuildParamsView(IReadOnlyList<ParamRow> rows)
    {
        var col = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
        for (var i = 0; i < rows.Count; i++)
        {
            var r = new LinearLayout(Context!) { Orientation = Orientation.Horizontal };
            var k = ControlHelpers.Text(Context!, rows[i].Name, TextRole.FaintCaption);
            TextStyles.ApplyFont(k, 12, 600);
            r.AddView(k, new LayoutParams(Dp(120), ViewGroup.LayoutParams.WrapContent));
            var v = new TextView(Context!) { Text = rows[i].Value, Typeface = Typeface.Monospace };
            TextStyles.ApplyFont(v, 11.5f, 400);
            v.SetTextColor(Palette.Text);
            r.AddView(v, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
            col.AddView(r, MarginTop(i > 0 ? 5 : 0));
        }
        return col;
    }

    private View BuildContextToggle(string label, bool open, Action onClick)
    {
        var row = new LinearLayout(Context!) { Orientation = Orientation.Horizontal, Clickable = true, Focusable = true };
        row.SetGravity(GravityFlags.CenterVertical);
        row.SetPadding(Dp(6), Dp(6), Dp(6), Dp(6));
        var chev = new ImageView(Context!) { ImportantForAccessibility = ImportantForAccessibility.No };
        chev.SetImageResource(Resource.Drawable.ic_chev);
        chev.SetColorFilter(Palette.FaintText);
        chev.Rotation = open ? 90f : 0f;
        row.AddView(chev, new LayoutParams(Dp(13), Dp(13)) { RightMargin = Dp(6) });
        var tv = ControlHelpers.Text(Context!, label, TextRole.FaintCaption);
        TextStyles.ApplyFont(tv, 11.5f, 700);
        row.AddView(tv);
        row.Click += (_, _) => onClick();
        return row;
    }

    private View BuildCueRow(CueRow row)
    {
        var isContext = row.Tone == CueRowTone.Context;
        var bgColor = row.Tone switch
        {
            CueRowTone.Flag => Palette.RowFlag,
            CueRowTone.Missing => Palette.RowMiss,
            CueRowTone.Context => Color.Transparent,
            _ => Palette.Fill
        };
        var card = new LinearLayout(Context!)
        {
            Orientation = Orientation.Horizontal,
            Background = bgColor == Color.Transparent ? null : ControlHelpers.Shape(Context!, bgColor, 10)
        };
        card.SetPadding(Dp(10), Dp(8), Dp(10), Dp(8));

        var num = new TextView(Context!) { Text = row.Number, Typeface = Typeface.Monospace };
        TextStyles.ApplyFont(num, 11.5f, 600);
        num.SetTextColor(Palette.FaintText);
        card.AddView(num, new LayoutParams(Dp(38), ViewGroup.LayoutParams.WrapContent));

        var col = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
        var src = ControlHelpers.Text(Context!, row.Source, TextRole.Body);
        TextStyles.ApplyFont(src, 12.5f, 400);
        src.SetTextColor(isContext ? Palette.FaintText : Palette.Text);
        src.SetLineSpacing(0, 1.3f);
        col.AddView(src);

        foreach (var (rid, text) in row.ReferenceLines)
            col.AddView(BuildReferenceLine(rid, text), MarginTop(4));
        if (row.ShowNoReference)
        {
            var noRef = ControlHelpers.Text(Context!, "没有时间上对应的官方句", TextRole.FaintCaption);
            TextStyles.ApplyFont(noRef, 11.5f, 400);
            col.AddView(noRef, MarginTop(4));
        }

        if (row.Unlisted.Count > 0)
        {
            var unlistedWrap = new WrappingRow(Context!, 5);
            foreach (var u in row.Unlisted)
            {
                var chip = new TextView(Context!) { Text = $"unlisted: {u}" };
                TextStyles.ApplyFont(chip, 10.5f, 700);
                chip.SetTextColor(Palette.UnlistedText);
                chip.Background = ControlHelpers.Shape(Context!, Palette.UnlistedSoft, 5);
                chip.SetPadding(Dp(6), Dp(1), Dp(6), Dp(1));
                unlistedWrap.AddView(chip);
            }
            col.AddView(unlistedWrap, MarginTop(4));
        }

        if (!isContext)
        {
            if (row.ResultText == "缺失")
            {
                var miss = ControlHelpers.Text(Context!, "（没有收到）", TextRole.FaintCaption);
                TextStyles.ApplyFont(miss, 12.5f, 400);
                col.AddView(miss, MarginTop(4));
            }
            else if (!string.IsNullOrEmpty(row.Translation))
            {
                var trans = new TextView(Context!) { Text = row.Translation };
                TextStyles.ApplyFont(trans, 12.5f, 400);
                trans.SetTextColor(row.ResultText == "未发送" ? Palette.FaintText : Palette.Translation);
                trans.SetLineSpacing(0, 1.3f);
                col.AddView(trans, MarginTop(4));
            }
            if (!string.IsNullOrEmpty(row.RepairedTranslation))
            {
                var sb = new SpannableStringBuilder($"修复后：{row.RepairedTranslation}");
                sb.SetSpan(new ForegroundColorSpan(Palette.FaintText), 0, 4, SpanTypes.ExclusiveExclusive);
                sb.SetSpan(new ForegroundColorSpan(Palette.Translation), 4, sb.Length(), SpanTypes.ExclusiveExclusive);
                var rep = new TextView(Context!);
                TextStyles.ApplyFont(rep, 12, 400);
                rep.SetText(sb, TextView.BufferType.Spannable);
                col.AddView(rep, MarginTop(3));
            }
            if (row.Glosses.Count > 0)
            {
                var glossWrap = new WrappingRow(Context!, 4);
                foreach (var g in row.Glosses)
                {
                    var sb = new SpannableStringBuilder($"{g.Term} {g.Meaning}");
                    sb.SetSpan(new ForegroundColorSpan(Palette.Text), 0, g.Term.Length, SpanTypes.ExclusiveExclusive);
                    sb.SetSpan(new ForegroundColorSpan(Palette.SecondaryText), g.Term.Length, sb.Length(), SpanTypes.ExclusiveExclusive);
                    if (g.Dropped)
                        sb.SetSpan(new StrikethroughSpan(), 0, sb.Length(), SpanTypes.ExclusiveExclusive);
                    var chip = new TextView(Context!) { Alpha = g.Dropped ? 0.55f : 1f };
                    TextStyles.ApplyFont(chip, 11, 400);
                    chip.SetText(sb, TextView.BufferType.Spannable);
                    var cbg = ControlHelpers.Shape(Context!, Palette.FillSecondary, 6);
                    if (g.Unlisted)
                        cbg.SetStroke(Dp(1), Palette.UnlistedLine);
                    chip.Background = cbg;
                    chip.SetPadding(Dp(7), Dp(2), Dp(7), Dp(2));
                    glossWrap.AddView(chip);
                }
                col.AddView(glossWrap, MarginTop(4));
            }

            // Result badges row
            var badges = new WrappingRow(Context!, 6);
            var (fg, bg) = TraceProcessTab.StateColors(row.ResultStyle);
            var stateChip = new TextView(Context!) { Text = row.ResultText };
            TextStyles.ApplyFont(stateChip, 10.5f, 700);
            stateChip.SetTextColor(fg);
            stateChip.Background = ControlHelpers.Shape(Context!, bg, 999);
            stateChip.SetPadding(Dp(8), Dp(2), Dp(8), Dp(2));
            badges.AddView(stateChip);

            if (row.SourceTag is { } sourceTag)
            {
                var (sfg, sbg) = row.SourceStyle switch
                {
                    "official" => (Palette.RefAccent, Palette.RefSoft),
                    "own" => (Palette.Warning, Color.Argb(38, 242, 176, 64)),
                    _ => (Palette.FaintText, Palette.Fill)
                };
                var srcChip = new TextView(Context!) { Text = sourceTag };
                TextStyles.ApplyFont(srcChip, 10.5f, 700);
                srcChip.SetTextColor(sfg);
                srcChip.Background = ControlHelpers.Shape(Context!, sbg, 999);
                srcChip.SetPadding(Dp(8), Dp(2), Dp(8), Dp(2));
                badges.AddView(srcChip);
            }
            col.AddView(badges, MarginTop(6));

            if (!string.IsNullOrEmpty(row.ResultNote))
            {
                var note = ControlHelpers.Text(Context!, row.ResultNote, TextRole.FaintCaption);
                TextStyles.ApplyFont(note, 11, 400);
                note.SetLineSpacing(0, 1.3f);
                col.AddView(note, MarginTop(3));
            }
        }
        else
        {
            var ctxState = ControlHelpers.Text(Context!, row.ResultText, TextRole.FaintCaption);
            TextStyles.ApplyFont(ctxState, 11, 400);
            col.AddView(ctxState, MarginTop(2));
        }

        card.AddView(col, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        return card;
    }

    private void BindSeries(SeriesResultView? view)
    {
        seriesHost.RemoveAllViews();
        if (view is null)
            return;

        if (!string.IsNullOrEmpty(view.ParseError))
        {
            var errRow = new LinearLayout(Context!) { Orientation = Orientation.Horizontal };
            errRow.SetGravity(GravityFlags.CenterVertical);
            var (fg, bg) = TraceProcessTab.StateColors("bad");
            var chip = new TextView(Context!) { Text = "解析失败" };
            TextStyles.ApplyFont(chip, 11, 700);
            chip.SetTextColor(fg);
            chip.Background = ControlHelpers.Shape(Context!, bg, 999);
            chip.SetPadding(Dp(8), Dp(2), Dp(8), Dp(2));
            errRow.AddView(chip, new LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { RightMargin = Dp(8) });
            var msg = ControlHelpers.Text(Context!, $"{view.ParseError}（正文见“原始数据”页）", TextRole.FaintCaption);
            TextStyles.ApplyFont(msg, 12.5f, 400);
            msg.SetTextColor(Palette.SecondaryText);
            errRow.AddView(msg, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
            seriesHost.AddView(errRow, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(12) });
        }

        seriesHost.AddView(BuildSeriesSection("剧情背景", BuildSpoilerView(view.Background, "点一下显示或隐藏剧情背景。")));
        seriesHost.AddView(BuildSeriesSection("人名术语对照表", BuildGlossaryView(view.Glossary, null)), MarginTop(12));

        var searchCol = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
        if (view.SearchLines.Count == 0)
        {
            searchCol.AddView(ControlHelpers.Text(Context!, "这次没有联网搜索", TextRole.FaintCaption));
        }
        else
        {
            foreach (var line in view.SearchLines)
            {
                var tv = ControlHelpers.Text(Context!, line, TextRole.Body);
                TextStyles.ApplyFont(tv, 12.5f, 400);
                tv.SetTextColor(Palette.SecondaryText);
                searchCol.AddView(tv, MarginTop(searchCol.ChildCount > 0 ? 4 : 0));
            }
        }
        seriesHost.AddView(BuildSeriesSection("联网搜索", searchCol), MarginTop(12));
    }

    private View BuildSeriesSection(string title, View body)
    {
        var wrap = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
        var heading = ControlHelpers.Text(Context!, title, TextRole.FaintCaption);
        TextStyles.ApplyFont(heading, 12.5f, 700);
        heading.SetTextColor(Palette.SecondaryText);
        wrap.AddView(heading, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(6) });
        var card = new FrameLayout(Context!) { Background = ControlHelpers.Shape(Context!, Palette.Fill, 14) };
        card.SetPadding(Dp(14), Dp(12), Dp(14), Dp(12));
        card.AddView(body);
        wrap.AddView(card);
        return wrap;
    }

    private LayoutParams MarginTop(float dp) => new(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
    {
        TopMargin = dp > 0 ? Dp(dp) : 0
    };

    private int Dp(float value) => Dimens.Dp(Context!, value);
}
