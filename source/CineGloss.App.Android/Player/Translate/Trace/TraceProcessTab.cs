using System.Globalization;
using Android.Content;
using Android.Graphics;
using Android.Text;
using Android.Text.Style;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Player.Translation.Trace;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player.Translate.Trace;

internal sealed class TraceProcessTab : LinearLayout
{
    private readonly LinearLayout timelineHost;
    private readonly LinearLayout cardsHost;
    private readonly TextView compTotalText;
    private readonly TextView compNoteText;
    private readonly LinearLayout compBandHost;
    private readonly LinearLayout compLegendHost;
    private readonly LinearLayout usageCard;
    private readonly TextView usageNoteText;
    private readonly LinearLayout usageRowsHost;
    private readonly Action<TracePartKey> onSelectPart;
    private bool sideBySide;

    public TraceProcessTab(Context context, Action<TracePartKey> onSelectPart) : base(context)
    {
        this.onSelectPart = onSelectPart;
        Orientation = Orientation.Vertical;

        timelineHost = new LinearLayout(context) { Orientation = Orientation.Vertical };
        cardsHost = new LinearLayout(context) { Orientation = Orientation.Vertical };

        // Composition card
        var compCard = new LinearLayout(context) { Orientation = Orientation.Vertical };
        compCard.Background = ControlHelpers.Shape(context, Palette.Fill, 14);
        compCard.SetPadding(Dp(14), Dp(12), Dp(14), Dp(12));

        var compHead = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        compHead.SetGravity(GravityFlags.CenterVertical);
        var compTitle = ControlHelpers.Text(context, "发出去的内容由什么组成", TextRole.BodyStrong);
        TextStyles.ApplyFont(compTitle, 14, 700);
        compTitle.SetTextColor(Palette.White);
        compHead.AddView(compTitle, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        compTotalText = new TextView(context) { Typeface = Typeface.Monospace };
        TextStyles.ApplyFont(compTotalText, 12, 600);
        compTotalText.SetTextColor(Palette.SecondaryText);
        compHead.AddView(compTotalText);
        compCard.AddView(compHead);

        compNoteText = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
        TextStyles.ApplyFont(compNoteText, 11.5f, 400);
        compCard.AddView(compNoteText, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dp(4)
        });

        compBandHost = new LinearLayout(context)
        {
            Orientation = Orientation.Horizontal,
            ClipToOutline = true,
            Background = ControlHelpers.Shape(context, Palette.FillSecondary, 6)
        };
        compCard.AddView(compBandHost, new LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(10))
        {
            TopMargin = Dp(12), BottomMargin = Dp(10)
        });

        compLegendHost = new LinearLayout(context) { Orientation = Orientation.Vertical };
        compCard.AddView(compLegendHost);
        cardsHost.AddView(compCard);

        // Usage card
        usageCard = new LinearLayout(context) { Orientation = Orientation.Vertical };
        usageCard.Background = ControlHelpers.Shape(context, Palette.Fill, 14);
        usageCard.SetPadding(Dp(14), Dp(12), Dp(14), Dp(12));
        var usageTitle = ControlHelpers.Text(context, "用量：估算和实际", TextRole.BodyStrong);
        TextStyles.ApplyFont(usageTitle, 14, 700);
        usageTitle.SetTextColor(Palette.White);
        usageCard.AddView(usageTitle);
        usageNoteText = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
        TextStyles.ApplyFont(usageNoteText, 11.5f, 400);
        usageCard.AddView(usageNoteText, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dp(4), BottomMargin = Dp(10)
        });
        usageRowsHost = new LinearLayout(context) { Orientation = Orientation.Vertical };
        usageCard.AddView(usageRowsHost);
        cardsHost.AddView(usageCard, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dp(12)
        });

        ApplyLayout();
    }

    public void SetSideBySide(bool value)
    {
        if (sideBySide == value && ChildCount > 0)
            return;
        sideBySide = value;
        ApplyLayout();
    }

    private void ApplyLayout()
    {
        RemoveAllViews();
        if (sideBySide)
        {
            Orientation = Orientation.Horizontal;
            AddView(timelineHost, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1.35f)
            {
                RightMargin = Dp(16)
            });
            AddView(cardsHost, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        }
        else
        {
            Orientation = Orientation.Vertical;
            AddView(timelineHost, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
            AddView(cardsHost, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            {
                TopMargin = Dp(14)
            });
        }
    }

    public void Bind(RequestTraceViewModel vm)
    {
        timelineHost.RemoveAllViews();
        for (var i = 0; i < vm.Steps.Count; i++)
            timelineHost.AddView(BuildStepView(vm.Steps[i], i == vm.Steps.Count - 1, vm.Arrivals));

        compTotalText.Text = vm.CompositionTotal;
        compNoteText.Text = vm.CompositionNote;
        compNoteText.Visibility = string.IsNullOrEmpty(vm.CompositionNote) ? ViewStates.Gone : ViewStates.Visible;
        compBandHost.RemoveAllViews();
        compLegendHost.RemoveAllViews();
        for (var i = 0; i < vm.Composition.Count; i++)
        {
            var slice = vm.Composition[i];
            var color = SliceColor(slice.ColorIndex);
            var seg = new View(Context!);
            seg.SetBackgroundColor(color);
            compBandHost.AddView(seg, new LayoutParams(0, ViewGroup.LayoutParams.MatchParent, Math.Max(1, slice.Tokens)));

            var legend = new LinearLayout(Context!)
            {
                Orientation = Orientation.Horizontal,
                Clickable = true,
                Focusable = true
            };
            legend.SetGravity(GravityFlags.CenterVertical);
            legend.SetPadding(Dp(8), Dp(6), Dp(8), Dp(6));
            if (slice.Key == TracePartKey.Reference)
                legend.Background = ControlHelpers.Shape(Context!, Palette.RefTint, 10);

            var swatch = new View(Context!) { Background = ControlHelpers.Shape(Context!, color, 3) };
            legend.AddView(swatch, new LayoutParams(Dp(10), Dp(10)) { RightMargin = Dp(10) });

            var textCol = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
            var name = ControlHelpers.Text(Context!, slice.Name, TextRole.Body);
            TextStyles.ApplyFont(name, 13, 600);
            name.SetTextColor(Palette.Text);
            textCol.AddView(name);
            if (!string.IsNullOrEmpty(slice.Note))
            {
                var note = ControlHelpers.Text(Context!, slice.Note, TextRole.FaintCaption);
                TextStyles.ApplyFont(note, 11, 400);
                textCol.AddView(note);
            }
            legend.AddView(textCol, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));

            var tokens = new TextView(Context!)
            {
                Text = string.Create(CultureInfo.InvariantCulture, $"{slice.Tokens:N0}"),
                Typeface = Typeface.Monospace
            };
            TextStyles.ApplyFont(tokens, 12, 600);
            tokens.SetTextColor(Palette.SecondaryText);
            legend.AddView(tokens, new LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
            {
                LeftMargin = Dp(8)
            });

            var partKey = slice.Key;
            legend.Click += (_, _) => onSelectPart(partKey);
            compLegendHost.AddView(legend, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        }

        usageCard.Visibility = vm.Usage.Count > 0 ? ViewStates.Visible : ViewStates.Gone;
        usageNoteText.Text = vm.UsageNote;
        usageNoteText.Visibility = string.IsNullOrEmpty(vm.UsageNote) ? ViewStates.Gone : ViewStates.Visible;
        usageRowsHost.RemoveAllViews();
        if (vm.Usage.Count > 0)
        {
            var header = new LinearLayout(Context!) { Orientation = Orientation.Horizontal };
            header.AddView(new View(Context!), new LayoutParams(Dp(68), 1));
            header.AddView(HeaderCell("发请求前估算"), new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
            header.AddView(HeaderCell("服务返回"), new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
            usageRowsHost.AddView(header, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            {
                BottomMargin = Dp(6)
            });

            foreach (var row in vm.Usage)
            {
                var line = new LinearLayout(Context!) { Orientation = Orientation.Horizontal };
                var lbl = ControlHelpers.Text(Context!, row.Label, TextRole.FaintCaption);
                TextStyles.ApplyFont(lbl, 12.5f, 400);
                lbl.SetTextColor(Palette.SecondaryText);
                line.AddView(lbl, new LayoutParams(Dp(68), ViewGroup.LayoutParams.WrapContent));

                var est = new TextView(Context!) { Typeface = Typeface.Monospace };
                TextStyles.ApplyFont(est, 12.5f, 600);
                var sb = new SpannableStringBuilder(row.Estimate);
                sb.SetSpan(new ForegroundColorSpan(Palette.Text), 0, sb.Length(), SpanTypes.ExclusiveExclusive);
                if (!string.IsNullOrEmpty(row.EstimateSuffix))
                {
                    var s = sb.Length();
                    sb.Append(row.EstimateSuffix);
                    sb.SetSpan(new ForegroundColorSpan(Palette.FaintText), s, sb.Length(), SpanTypes.ExclusiveExclusive);
                }
                est.SetText(sb, TextView.BufferType.Spannable);
                line.AddView(est, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(8) });

                var actCol = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
                var act = new TextView(Context!) { Text = row.Actual, Typeface = Typeface.Monospace };
                TextStyles.ApplyFont(act, 12.5f, 600);
                act.SetTextColor(Palette.Text);
                actCol.AddView(act);
                if (row.Meter is { } ratio)
                {
                    var track = new FrameLayout(Context!)
                    {
                        Background = ControlHelpers.Shape(Context!, Palette.FillSecondary, 3)
                    };
                    var fillColor = row.MeterStyle == "ok" ? Palette.Success : Palette.Accent;
                    var fill = new View(Context!) { Background = ControlHelpers.Shape(Context!, fillColor, 3) };
                    track.AddView(fill, new FrameLayout.LayoutParams(0, Dp(5)));
                    var clamped = Math.Clamp(ratio, 0, 1);
                    track.Post(() =>
                    {
                        if (track.Width > 0 && fill.LayoutParameters is FrameLayout.LayoutParams lp)
                        {
                            lp.Width = (int)Math.Round(track.Width * clamped);
                            fill.LayoutParameters = lp;
                        }
                    });
                    actCol.AddView(track, new LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(5))
                    {
                        TopMargin = Dp(4)
                    });
                }
                line.AddView(actCol, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
                usageRowsHost.AddView(line, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
                {
                    TopMargin = Dp(8)
                });
            }
        }
    }

    private TextView HeaderCell(string text)
    {
        var tv = ControlHelpers.Text(Context!, text, TextRole.FaintCaption);
        TextStyles.ApplyFont(tv, 11, 700);
        return tv;
    }

    private View BuildStepView(TraceStep step, bool isLast, ArrivalChart? arrivals)
    {
        var row = new LinearLayout(Context!) { Orientation = Orientation.Horizontal };
        var markerCol = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
        markerCol.SetGravity(GravityFlags.CenterHorizontal);

        var (fg, bg) = StateColors(step.Style);
        var circle = new FrameLayout(Context!) { Background = ControlHelpers.Shape(Context!, bg, 999) };
        var icon = new ImageView(Context!) { ImportantForAccessibility = ImportantForAccessibility.No };
        icon.SetImageResource(step.Style == "ok" ? Resource.Drawable.ic_check : Resource.Drawable.ic_x);
        icon.SetColorFilter(fg);
        circle.AddView(icon, new FrameLayout.LayoutParams(Dp(12), Dp(12), GravityFlags.Center));
        markerCol.AddView(circle, new LayoutParams(Dp(22), Dp(22)));

        if (!isLast)
        {
            var line = new View(Context!);
            line.SetBackgroundColor(Palette.Divider);
            markerCol.AddView(line, new LayoutParams(Dp(2), 0, 1f) { TopMargin = Dp(4) });
        }
        row.AddView(markerCol, new LayoutParams(Dp(22), ViewGroup.LayoutParams.MatchParent) { RightMargin = Dp(12) });

        var body = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
        var head = new LinearLayout(Context!) { Orientation = Orientation.Horizontal };
        head.SetGravity(GravityFlags.CenterVertical);
        var title = ControlHelpers.Text(Context!, step.Title, TextRole.BodyStrong);
        TextStyles.ApplyFont(title, 14, 700);
        title.SetTextColor(Palette.Text);
        head.AddView(title, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        if (!string.IsNullOrEmpty(step.Time))
        {
            var time = new TextView(Context!) { Text = step.Time, Typeface = Typeface.Monospace };
            TextStyles.ApplyFont(time, 11.5f, 600);
            time.SetTextColor(Palette.FaintText);
            head.AddView(time, new LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
            {
                LeftMargin = Dp(8)
            });
        }
        body.AddView(head);

        var desc = new TextView(Context!);
        TextStyles.ApplyFont(desc, 13, 400);
        desc.SetTextColor(Palette.SecondaryText);
        desc.SetLineSpacing(0, 1.4f);
        desc.SetText(FormatInline(step.Text), TextView.BufferType.Spannable);
        body.AddView(desc, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dp(4)
        });

        if (step.Details is { Count: > 0 })
        {
            foreach (var detail in step.Details)
                body.AddView(BuildStepDetailFold(detail));
        }

        if (step.ShowArrivals && arrivals is { Buckets.Count: > 0 })
            body.AddView(BuildArrivalChart(arrivals));

        body.SetPadding(0, 0, 0, isLast ? 0 : Dp(16));
        row.AddView(body, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        return row;
    }

    private View BuildStepDetailFold(TraceStepDetail detail)
    {
        var wrap = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
        var toggle = new LinearLayout(Context!)
        {
            Orientation = Orientation.Horizontal,
            Clickable = true,
            Focusable = true,
            Background = ControlHelpers.Shape(Context!, Palette.Fill, 10)
        };
        toggle.SetGravity(GravityFlags.CenterVertical);
        toggle.SetPadding(Dp(10), Dp(6), Dp(12), Dp(6));
        var chev = new ImageView(Context!) { ImportantForAccessibility = ImportantForAccessibility.No };
        chev.SetImageResource(Resource.Drawable.ic_chev);
        chev.SetColorFilter(Palette.FaintText);
        toggle.AddView(chev, new LayoutParams(Dp(13), Dp(13)) { RightMargin = Dp(6) });
        var label = ControlHelpers.Text(Context!, detail.Summary, TextRole.FaintCaption);
        TextStyles.ApplyFont(label, 12, 600);
        toggle.AddView(label);
        wrap.AddView(toggle, new LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dp(6)
        });

        var listBg = ControlHelpers.Shape(Context!, Palette.Fill, 10);
        listBg.SetStroke(Dp(Dimens.Hairline), Palette.Divider);
        var list = new LinearLayout(Context!)
        {
            Orientation = Orientation.Vertical,
            Background = listBg,
            Visibility = ViewStates.Gone
        };
        list.SetPadding(Dp(12), Dp(8), Dp(12), Dp(8));
        foreach (var item in detail.Items)
        {
            var tv = ControlHelpers.Text(Context!, item, TextRole.FaintCaption);
            TextStyles.ApplyFont(tv, 12, 400);
            tv.SetTextColor(Palette.SecondaryText);
            tv.SetLineSpacing(0, 1.35f);
            list.AddView(tv, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            {
                TopMargin = list.ChildCount > 0 ? Dp(3) : 0
            });
        }
        wrap.AddView(list, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dp(4)
        });

        var open = false;
        toggle.Click += (_, _) =>
        {
            open = !open;
            chev.Rotation = open ? 90f : 0f;
            list.Visibility = open ? ViewStates.Visible : ViewStates.Gone;
        };
        return wrap;
    }

    private View BuildArrivalChart(ArrivalChart chart)
    {
        var wrap = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
        var max = Math.Max(1, chart.Buckets.Max());
        var bars = new LinearLayout(Context!) { Orientation = Orientation.Horizontal };
        bars.SetGravity(GravityFlags.Bottom);
        var border = ControlHelpers.Shape(Context!, Color.Transparent, 0);
        bars.SetPadding(0, 0, 0, Dp(2));
        for (var i = 0; i < chart.Buckets.Count; i++)
        {
            var val = chart.Buckets[i];
            var bar = new View(Context!);
            if (val > 0)
            {
                var h = Math.Max(Dp(3), (int)Math.Round(Dp(30) * val / (double)max));
                bar.Background = ControlHelpers.Shape(Context!, Color.Argb(191, 91, 140, 255), 2);
                bars.AddView(bar, new LayoutParams(0, h, 1f) { LeftMargin = i > 0 ? Dp(2) : 0 });
            }
            else
            {
                bars.AddView(bar, new LayoutParams(0, 1, 1f) { LeftMargin = i > 0 ? Dp(2) : 0 });
            }
        }
        wrap.AddView(bars, new LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(34)) { TopMargin = Dp(8) });
        var divider = new View(Context!);
        divider.SetBackgroundColor(Palette.Divider);
        wrap.AddView(divider, new LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(Dimens.Hairline)));

        var labels = new LinearLayout(Context!) { Orientation = Orientation.Horizontal };
        labels.AddView(ChartLabel(chart.StartLabel, GravityFlags.Left), new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        labels.AddView(ChartLabel(chart.MiddleLabel, GravityFlags.CenterHorizontal), new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        labels.AddView(ChartLabel(chart.EndLabel, GravityFlags.Right), new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        wrap.AddView(labels, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(4) });
        return wrap;
    }

    private TextView ChartLabel(string text, GravityFlags gravity)
    {
        var tv = new TextView(Context!) { Text = text, Typeface = Typeface.Monospace, Gravity = gravity };
        TextStyles.ApplyFont(tv, 11, 400);
        tv.SetTextColor(Palette.FaintText);
        return tv;
    }

    private static ISpannable FormatInline(string text)
    {
        var sb = new SpannableStringBuilder();
        var i = 0;
        while (i < text.Length)
        {
            var nextCode = text.IndexOf('`', i);
            var nextBold = text.IndexOf("**", i, StringComparison.Ordinal);
            var next = -1;
            var isCode = false;
            if (nextCode >= 0 && (nextBold < 0 || nextCode < nextBold))
            {
                next = nextCode;
                isCode = true;
            }
            else if (nextBold >= 0)
            {
                next = nextBold;
            }

            if (next < 0)
            {
                sb.Append(text[i..]);
                break;
            }
            if (next > i)
                sb.Append(text[i..next]);

            if (isCode)
            {
                var end = text.IndexOf('`', next + 1);
                if (end < 0)
                {
                    sb.Append(text[next..]);
                    break;
                }
                var start = sb.Length();
                sb.Append(text[(next + 1)..end]);
                sb.SetSpan(new TypefaceSpan("monospace"), start, sb.Length(), SpanTypes.ExclusiveExclusive);
                sb.SetSpan(new ForegroundColorSpan(Palette.Text), start, sb.Length(), SpanTypes.ExclusiveExclusive);
                i = end + 1;
            }
            else
            {
                var end = text.IndexOf("**", next + 2, StringComparison.Ordinal);
                if (end < 0)
                {
                    sb.Append(text[next..]);
                    break;
                }
                var start = sb.Length();
                sb.Append(text[(next + 2)..end]);
                sb.SetSpan(new StyleSpan(TypefaceStyle.Bold), start, sb.Length(), SpanTypes.ExclusiveExclusive);
                sb.SetSpan(new ForegroundColorSpan(Palette.Text), start, sb.Length(), SpanTypes.ExclusiveExclusive);
                i = end + 2;
            }
        }
        return sb;
    }

    internal static (Color Fg, Color Bg) StateColors(string style) => style switch
    {
        "ok" => (Palette.Success, Color.Argb(38, 60, 207, 127)),
        "run" => (Palette.Accent, Palette.AccentSoft),
        "bad" => (Palette.DangerText, Palette.DangerSurface),
        "warn" => (Palette.Warning, Color.Argb(38, 242, 176, 64)),
        _ => (Palette.SecondaryText, Palette.FillSecondary)
    };

    private static Color SliceColor(int index) => index switch
    {
        1 => Palette.TraceC1,
        2 => Palette.TraceC2,
        3 => Palette.TraceC3,
        4 => Palette.TraceC4,
        5 => Palette.TraceC5,
        6 => Palette.TraceC6,
        8 => Palette.RefAccent,
        9 => Palette.TraceBg,
        _ => Palette.TraceC7
    };

    private int Dp(float value) => Dimens.Dp(Context!, value);
}
