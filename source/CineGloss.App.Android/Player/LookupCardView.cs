using Android.Content;
using Android.Text;
using Android.Text.Style;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Lexicon;
using CineGloss.Presentation.Player.Lookup;
using CineGloss.App.Android.Ui.Controls;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player;

internal sealed class LookupCardView : LinearLayout
{
    public LookupCardView(Context context) : base(context)
    {
        Orientation = Orientation.Vertical;
    }

    public void Bind(LookupCard card)
    {
        RemoveAllViews();
        var context = Context!;

        // 1. Headword + phonetics
        var header = new TextView(context);
        header.SetIncludeFontPadding(false);
        var titleBuilder = new SpannableStringBuilder(card.Headword);
        titleBuilder.SetSpan(new AbsoluteSizeSpan(Dimens.Sp(context, 22), false), 0, card.Headword.Length, SpanTypes.ExclusiveExclusive);
        titleBuilder.SetSpan(new StyleSpan(global::Android.Graphics.TypefaceStyle.Bold), 0, card.Headword.Length, SpanTypes.ExclusiveExclusive);
        titleBuilder.SetSpan(new ForegroundColorSpan(Palette.White), 0, card.Headword.Length, SpanTypes.ExclusiveExclusive);
        if (!string.IsNullOrEmpty(card.Phonetics))
        {
            var start = titleBuilder.Length();
            titleBuilder.Append("   ");
            titleBuilder.Append(card.Phonetics);
            titleBuilder.SetSpan(new AbsoluteSizeSpan(Dimens.Sp(context, 13), false), start, titleBuilder.Length(), SpanTypes.ExclusiveExclusive);
            titleBuilder.SetSpan(new ForegroundColorSpan(Palette.SecondaryText), start, titleBuilder.Length(), SpanTypes.ExclusiveExclusive);
        }
        TextStyles.ApplyFont(header, 13, 400);
        header.SetText(titleBuilder, TextView.BufferType.Spannable);
        AddView(header, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));

        // 2. Inflection hint
        if (!string.IsNullOrEmpty(card.InflectionHint))
        {
            var hint = CreateText(card.InflectionHint, 12, Palette.SecondaryText, 400);
            AddView(hint, MarginTop(2));
        }

        // 3. Exam tags
        if (card.Tags.Count > 0)
        {
            var tagRow = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            foreach (var tag in card.Tags)
            {
                var (label, bg, fg) = tag switch
                {
                    ExamLabel.Kaoyan => ("考研", Palette.KaoyanBg, Palette.KaoyanText),
                    ExamLabel.Cet6 => ("六级", Palette.Cet6Bg, Palette.Cet6Text),
                    _ => ("超纲词", Palette.FillSecondary, Palette.SecondaryText)
                };
                var pill = CreateText(label, 11, fg, 700);
                pill.Background = ControlHelpers.Shape(context, bg, Dimens.PillRadius);
                pill.SetPadding(Dp(9), Dp(2), Dp(9), Dp(2));
                tagRow.AddView(pill, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
                {
                    RightMargin = Dp(6)
                });
            }
            AddView(tagRow, MarginTop(8));
        }

        // 4. Phrase box
        if (card.Phrase is { } phrase)
        {
            var box = new LinearLayout(context) { Orientation = Orientation.Vertical };
            box.Background = ControlHelpers.Shape(context, Palette.PhraseBg, 12);
            box.SetPadding(Dp(12), Dp(9), Dp(12), Dp(9));
            var label = CreateText($"短语 {phrase.Phrase}", 12, Palette.PhraseText, 600);
            box.AddView(label);
            if (!string.IsNullOrEmpty(phrase.Meaning))
            {
                var meaning = CreateText(phrase.Meaning, 14, Palette.CardBody, 400, 1.35f);
                box.AddView(meaning, MarginTop(2));
            }
            if (!string.IsNullOrEmpty(phrase.ContextText))
            {
                var ctx = new TextView(context);
                ctx.SetIncludeFontPadding(false);
                var b = new SpannableStringBuilder("本句中：");
                var split = b.Length();
                b.SetSpan(new ForegroundColorSpan(Palette.PhraseText), 0, split, SpanTypes.ExclusiveExclusive);
                b.Append(phrase.ContextText);
                b.SetSpan(new ForegroundColorSpan(Palette.SecondaryText), split, b.Length(), SpanTypes.ExclusiveExclusive);
                TextStyles.ApplyFont(ctx, 13, 400);
                ctx.SetLineSpacing(0, 1.3f);
                ctx.SetText(b, TextView.BufferType.Spannable);
                box.AddView(ctx, MarginTop(3));
            }
            AddView(box, MarginTop(10));
        }

        // 5. Context box
        if (card.Context is { } ctxBox)
        {
            var box = new LinearLayout(context) { Orientation = Orientation.Vertical };
            box.Background = ControlHelpers.Shape(context, ctxBox.IsPending ? Palette.Fill : Palette.AccentSoft, 12);
            box.SetPadding(Dp(12), Dp(9), Dp(12), Dp(9));
            var headerText = CreateText("本句中", 11, ctxBox.IsPending ? Palette.SecondaryText : Palette.CardContextTitle, 600);
            box.AddView(headerText);
            var body = CreateText(ctxBox.Text, 14, ctxBox.IsPending ? Palette.SecondaryText : Palette.White, 400, 1.35f);
            box.AddView(body, MarginTop(2));
            AddView(box, MarginTop(10));
        }

        // 6. Dictionary senses
        if (card.Senses.Count > 0)
        {
            var stack = new LinearLayout(context) { Orientation = Orientation.Vertical };
            for (var i = 0; i < card.Senses.Count; i++)
            {
                var sense = CreateText($"{i + 1}. {card.Senses[i]}", 14, Palette.SecondaryText, 400, 1.45f);
                stack.AddView(sense, MarginTop(i == 0 ? 0 : 2));
            }
            AddView(stack, MarginTop(8));
        }

        // 7. Own senses
        if (card.Own is { } own && own.Senses.Count > 0)
        {
            var stack = new LinearLayout(context) { Orientation = Orientation.Vertical };
            stack.AddView(CreateText($"{own.Word} 本身", 12, Palette.SecondaryText, 500));
            for (var i = 0; i < own.Senses.Count; i++)
                stack.AddView(CreateText($"{i + 1}. {own.Senses[i]}", 14, Palette.SecondaryText, 400, 1.4f), MarginTop(2));
            AddView(stack, MarginTop(8));
        }

        // 8. Note
        if (!string.IsNullOrEmpty(card.Note))
        {
            AddView(CreateText(card.Note, 12, Palette.FaintText, 400, 1.35f), MarginTop(8));
        }
    }

    private TextView CreateText(string text, float sp, global::Android.Graphics.Color color, int weight, float lineMult = 1.2f)
    {
        var view = new TextView(Context!) { Text = text };
        view.SetIncludeFontPadding(false);
        TextStyles.ApplyFont(view, sp, weight);
        view.SetTextColor(color);
        view.SetLineSpacing(0, lineMult);
        return view;
    }

    private LayoutParams MarginTop(float dp) => new(LayoutParams.MatchParent, LayoutParams.WrapContent) { TopMargin = Dp(dp) };
    private int Dp(float value) => Dimens.Dp(Context!, value);
}
