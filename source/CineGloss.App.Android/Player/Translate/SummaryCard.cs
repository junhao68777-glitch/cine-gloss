using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Player.Translation;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player.Translate;

internal sealed class SummaryCard : LinearLayout
{
    private readonly View statusDot;
    private readonly TextView titleView;
    private readonly TextView descView;
    private readonly TextView configErrorView;
    private readonly TextView percentNumber;
    private readonly TextView countView;
    private readonly SegmentedBar progressBar;
    private readonly (TextView Label, TextView Value)[] tiles;
    private readonly TextView referenceNote;
    private readonly View referenceNoteDot;
    private readonly TextView modelHint;

    public SelectionBlock TrackBlock { get; }
    public SelectionBlock ReferenceBlock { get; }
    public SelectionBlock ModelBlock { get; }
    public SelectionBlock EffortBlock { get; }

    public SummaryCard(Context context, bool wideTiles) : base(context)
    {
        Orientation = Orientation.Vertical;
        Background = ControlHelpers.Shape(context, Palette.Fill, 16);
        var pad = Dimens.Dp(context, 14);
        SetPadding(pad, pad, pad, pad);

        TrackBlock = new SelectionBlock(context, "字幕轨");
        AddView(TrackBlock, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        ReferenceBlock = new SelectionBlock(context, "参考译文");
        AddView(ReferenceBlock, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, 8)
        });

        var refNoteRow = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        refNoteRow.SetGravity(GravityFlags.CenterVertical);
        referenceNoteDot = new View(context)
        {
            Background = ControlHelpers.Shape(context, Palette.Warning, Dimens.PillRadius),
            Visibility = ViewStates.Gone
        };
        var smallDot = Dimens.Dp(context, 6);
        refNoteRow.AddView(referenceNoteDot, new LayoutParams(smallDot, smallDot)
        {
            RightMargin = Dimens.Dp(context, 6)
        });
        referenceNote = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
        TextStyles.ApplyFont(referenceNote, 11.5f, 400);
        refNoteRow.AddView(referenceNote, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        AddView(refNoteRow, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, 6)
        });

        // Status row
        var statusRow = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        statusRow.SetGravity(GravityFlags.CenterVertical);
        statusDot = new View(context);
        var dotSize = Dimens.Dp(context, 8);
        statusRow.AddView(statusDot, new LayoutParams(dotSize, dotSize)
        {
            RightMargin = Dimens.Dp(context, 8)
        });
        titleView = ControlHelpers.Text(context, "未翻译", TextRole.BodyStrong);
        TextStyles.ApplyFont(titleView, 15, 700);
        titleView.SetTextColor(Palette.White);
        statusRow.AddView(titleView, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        AddView(statusRow, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, 14)
        });

        descView = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
        TextStyles.ApplyFont(descView, 12.5f, 400);
        descView.SetTextColor(Palette.SecondaryText);
        AddView(descView, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, 4)
        });

        configErrorView = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
        configErrorView.SetTextColor(Palette.Warning);
        configErrorView.Visibility = ViewStates.Gone;
        AddView(configErrorView, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, 4)
        });

        // Big percentage + count
        var pctRow = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        pctRow.SetGravity(GravityFlags.Bottom);
        var pctGroup = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        pctGroup.SetGravity(GravityFlags.Bottom);
        percentNumber = new TextView(context) { Text = "0" };
        TextStyles.ApplyFont(percentNumber, 44, 800);
        percentNumber.SetTextColor(Palette.White);
        percentNumber.SetIncludeFontPadding(false);
        var pctSymbol = new TextView(context) { Text = "%" };
        TextStyles.ApplyFont(pctSymbol, 22, 700);
        pctSymbol.SetTextColor(Palette.SecondaryText);
        pctSymbol.SetPadding(Dimens.Dp(context, 2), 0, 0, Dimens.Dp(context, 5));
        pctGroup.AddView(percentNumber);
        pctGroup.AddView(pctSymbol);
        pctRow.AddView(pctGroup, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));

        countView = ControlHelpers.Text(context, "0 / 0 条", TextRole.FaintCaption);
        TextStyles.ApplyFont(countView, 12.5f, 500);
        countView.SetTextColor(Palette.SecondaryText);
        countView.SetPadding(0, 0, 0, Dimens.Dp(context, 6));
        pctRow.AddView(countView);
        AddView(pctRow, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, 8)
        });

        // Segmented progress bar
        progressBar = new SegmentedBar(context);
        AddView(progressBar, new LayoutParams(ViewGroup.LayoutParams.MatchParent, Dimens.Dp(context, 14))
        {
            TopMargin = Dimens.Dp(context, 4)
        });

        // 4 stat tiles
        tiles = new (TextView, TextView)[4];
        var grid = new LinearLayout(context) { Orientation = Orientation.Vertical };
        var gap = Dimens.Dp(context, 8);
        if (wideTiles)
        {
            var row = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            for (var i = 0; i < 4; i++)
            {
                var (tile, lbl, val) = CreateTile(context);
                tiles[i] = (lbl, val);
                row.AddView(tile, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
                {
                    LeftMargin = i > 0 ? gap : 0
                });
            }
            grid.AddView(row);
        }
        else
        {
            for (var r = 0; r < 2; r++)
            {
                var row = new LinearLayout(context) { Orientation = Orientation.Horizontal };
                for (var c = 0; c < 2; c++)
                {
                    var idx = r * 2 + c;
                    var (tile, lbl, val) = CreateTile(context);
                    tiles[idx] = (lbl, val);
                    row.AddView(tile, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
                    {
                        LeftMargin = c > 0 ? gap : 0
                    });
                }
                grid.AddView(row, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
                {
                    TopMargin = r > 0 ? gap : 0
                });
            }
        }
        AddView(grid, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, 12)
        });

        // Model & effort row
        var modelRow = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        ModelBlock = new SelectionBlock(context, "模型");
        EffortBlock = new SelectionBlock(context, "思考强度");
        modelRow.AddView(ModelBlock, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1.5f));
        modelRow.AddView(EffortBlock, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
        {
            LeftMargin = gap
        });
        AddView(modelRow, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, 12)
        });

        modelHint = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
        TextStyles.ApplyFont(modelHint, 11.5f, 400);
        AddView(modelHint, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, 6)
        });
    }

    public void Update(TranslationPanelViewModel panel, PlayerReference reference, TranslationModelChoice choice,
        string trackValue, bool trackCanOpen, bool trackIsAuto, double? playhead)
    {
        TrackBlock.SetState(trackIsAuto ? "字幕轨 · 自动选择" : "字幕轨", trackValue, trackCanOpen);
        ReferenceBlock.SetState("参考译文", reference.BoxText.Length > 0 ? reference.BoxText : "没有中文字幕，不使用参考",
            reference.CanOpen && !reference.IsLocked, reference.IsLocked);
        referenceNote.Text = reference.NoteText;
        referenceNote.SetTextColor(reference.NoteIsWarning ? Palette.Warning : Palette.FaintText);
        referenceNoteDot.Visibility = reference.NoteIsWarning ? ViewStates.Visible : ViewStates.Gone;

        var statusColor = panel.StatusStyle switch
        {
            "run" => Palette.Accent,
            "ok" => Palette.Success,
            "bad" => Palette.Danger,
            "warn" => Palette.Warning,
            _ => Palette.FaintText
        };
        statusDot.Background = ControlHelpers.Shape(Context!, statusColor, Dimens.PillRadius);
        titleView.Text = panel.Title;
        descView.Text = panel.Description;
        configErrorView.Text = panel.ConfigurationErrorText ?? string.Empty;
        configErrorView.Visibility = string.IsNullOrEmpty(panel.ConfigurationErrorText) ? ViewStates.Gone : ViewStates.Visible;

        percentNumber.Text = panel.Percent.ToString(System.Globalization.CultureInfo.InvariantCulture);
        countView.Text = panel.CountText;
        progressBar.SetData(panel.Segments, playhead);

        for (var i = 0; i < tiles.Length && i < panel.StatTiles.Count; i++)
        {
            tiles[i].Label.Text = panel.StatTiles[i].Label;
            tiles[i].Value.Text = panel.StatTiles[i].Value;
        }

        ModelBlock.SetState("模型", choice.Model, !choice.IsLocked, choice.IsLocked);
        var effortLabel = choice.EffortOptions.FirstOrDefault(o => o.Value == choice.ReasoningEffort)?.Label ?? "默认";
        EffortBlock.SetState("思考强度", effortLabel, !choice.IsLocked, choice.IsLocked);
        modelHint.Text = choice.HintText;
    }

    private static (LinearLayout Container, TextView Label, TextView Value) CreateTile(Context context)
    {
        var box = new LinearLayout(context) { Orientation = Orientation.Vertical };
        box.Background = ControlHelpers.Shape(context, Palette.FillSecondary, 10);
        box.SetPadding(Dimens.Dp(context, 10), Dimens.Dp(context, 8), Dimens.Dp(context, 10), Dimens.Dp(context, 8));
        var label = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
        TextStyles.ApplyFont(label, 11, 400);
        label.SetTextColor(Palette.FaintText);
        var value = ControlHelpers.Text(context, "—", TextRole.BodyStrong);
        TextStyles.ApplyFont(value, 14, 700);
        value.SetTextColor(Palette.White);
        box.AddView(label);
        box.AddView(value, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, 2)
        });
        return (box, label, value);
    }

    private sealed class SegmentedBar : View
    {
        private readonly Paint paint = new(PaintFlags.AntiAlias);
        private IReadOnlyList<ProgressSegment> segments = [];
        private double? playhead;

        public SegmentedBar(Context context) : base(context) { }

        public void SetData(IReadOnlyList<ProgressSegment> next, double? nextPlayhead)
        {
            segments = next;
            playhead = nextPlayhead;
            Invalidate();
        }

        protected override void OnDraw(Canvas canvas)
        {
            base.OnDraw(canvas);
            var h = Height;
            var w = Width;
            if (w <= 0 || h <= 0)
                return;

            var barH = Dimens.Dp(Context!, 8);
            var top = (h - barH) / 2f;
            var radius = barH / 2f;

            paint.Color = Palette.FillSecondary;
            canvas.DrawRoundRect(0, top, w, top + barH, radius, radius, paint);

            foreach (var seg in segments)
            {
                var left = (float)(Math.Clamp(seg.Start, 0, 1) * w);
                var right = (float)(Math.Clamp(seg.Start + seg.Width, 0, 1) * w);
                if (right - left < 1f)
                    right = left + 1f;
                paint.Color = seg.Kind switch
                {
                    SegmentKind.Done => Palette.Success,
                    SegmentKind.Active => Palette.Accent,
                    SegmentKind.Failed => Palette.Danger,
                    _ => Palette.FillSelected
                };
                canvas.DrawRoundRect(left, top, right, top + barH, radius, radius, paint);
            }

            if (playhead is { } pos)
            {
                var px = (float)(Math.Clamp(pos, 0, 1) * w);
                var markerW = Dimens.Dp(Context!, 2);
                paint.Color = Palette.White;
                canvas.DrawRoundRect(px - markerW / 2f, 0, px + markerW / 2f, h, markerW / 2f, markerW / 2f, paint);
            }
        }
    }
}
