using CineGloss.Core.Lexicon;
using CineGloss.Presentation.Player.Lookup;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.UI;

namespace CineGloss.App.Windows.Controls;

public sealed partial class LookupCardView : UserControl
{
    private static readonly FontFamily TitleFont = new("Segoe UI");
    private static readonly FontFamily BodyFont = new("Microsoft YaHei UI");

    private static readonly SolidColorBrush WhiteBrush = new(Colors.White);
    private static readonly SolidColorBrush MutedBrush = new(Color.FromArgb(0xFF, 0xB4, 0xB4, 0xBC));
    private static readonly SolidColorBrush BodyBrush = new(Color.FromArgb(0xFF, 0xD6, 0xD6, 0xDC));
    private static readonly SolidColorBrush NoteBrush = new(Color.FromArgb(0xFF, 0x7C, 0x7C, 0x86));

    private static readonly SolidColorBrush KyBg = new(Color.FromArgb(0x33, 0xFF, 0x9F, 0x43));
    private static readonly SolidColorBrush KyFg = new(Color.FromArgb(0xFF, 0xFF, 0xB6, 0x72));
    private static readonly SolidColorBrush Cet6Bg = new(Color.FromArgb(0x33, 0x4F, 0xB3, 0xFF));
    private static readonly SolidColorBrush Cet6Fg = new(Color.FromArgb(0xFF, 0x8F, 0xD0, 0xFF));
    private static readonly SolidColorBrush BeyondBg = new(Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF));

    private static readonly SolidColorBrush PhraseBg = new(Color.FromArgb(0x1F, 0x3C, 0xCF, 0x7F));
    private static readonly SolidColorBrush PhraseAccent = new(Color.FromArgb(0xFF, 0x3C, 0xCF, 0x7F));
    private static readonly SolidColorBrush PhraseTitleFg = new(Color.FromArgb(0xFF, 0x8F, 0xE5, 0xB5));

    private static readonly SolidColorBrush PendingBg = new(Color.FromArgb(0x0D, 0xFF, 0xFF, 0xFF));
    private static readonly SolidColorBrush ReadyBg = new(Color.FromArgb(0x29, 0x4C, 0x7D, 0xFF));
    private static readonly SolidColorBrush ReadyAccent = new(Color.FromArgb(0xFF, 0x4C, 0x7D, 0xFF));
    private static readonly SolidColorBrush ReadyTitleFg = new(Color.FromArgb(0xFF, 0x9D, 0xB8, 0xFF));

    public LookupCardView()
    {
        InitializeComponent();
    }

    /// <summary>True from opening a card until <see cref="FadeIn"/>: the card is laid out but still transparent.</summary>
    public bool FadePending { get; private set; }

    public event EventHandler? CardPointerEntered;
    public event EventHandler? CardPointerExited;

    public void Show(LookupCard card)
    {
        if (Visibility != Visibility.Visible)
        {
            // Opening (not switching words): stay transparent until positioned, then fade in.
            Opacity = 0;
            FadePending = true;
        }
        ContentStack.Children.Clear();

        // 1. Headword + phonetics
        var header = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            AllowFocusOnInteraction = false,
            IsTextSelectionEnabled = false
        };
        header.Inlines.Add(new Run
        {
            Text = card.Headword,
            FontFamily = TitleFont,
            FontSize = 22,
            FontWeight = FontWeights.Bold,
            Foreground = WhiteBrush
        });
        if (!string.IsNullOrEmpty(card.Phonetics))
        {
            header.Inlines.Add(new Run { Text = "  ", FontSize = 13 });
            header.Inlines.Add(new Run
            {
                Text = card.Phonetics,
                FontFamily = BodyFont,
                FontSize = 13,
                Foreground = MutedBrush
            });
        }
        ContentStack.Children.Add(header);

        // 2. Inflection hint
        if (!string.IsNullOrEmpty(card.InflectionHint))
        {
            ContentStack.Children.Add(CreateText(card.InflectionHint, 12, MutedBrush, new Thickness(0, 2, 0, 0)));
        }

        // 3. Exam tags
        if (card.Tags.Count > 0)
        {
            var tagRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 4,
                Margin = new Thickness(0, 6, 0, 0),
                AllowFocusOnInteraction = false
            };
            foreach (var tag in card.Tags)
            {
                var (text, bg, fg) = tag switch
                {
                    ExamLabel.Kaoyan => ("考研", KyBg, KyFg),
                    ExamLabel.Cet6 => ("六级", Cet6Bg, Cet6Fg),
                    _ => ("超纲词", BeyondBg, MutedBrush)
                };
                tagRow.Children.Add(new Border
                {
                    Background = bg,
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(7, 1, 7, 1),
                    AllowFocusOnInteraction = false,
                    Child = CreateText(text, 11, fg)
                });
            }
            ContentStack.Children.Add(tagRow);
        }

        // 4. Phrase box
        if (card.Phrase is { } phrase)
        {
            var body = new StackPanel { Spacing = 2, AllowFocusOnInteraction = false };
            body.Children.Add(CreateText($"短语 {phrase.Phrase}", 12, PhraseTitleFg, weight: FontWeights.SemiBold));
            if (!string.IsNullOrEmpty(phrase.Meaning))
                body.Children.Add(CreateText(phrase.Meaning, 13, BodyBrush, lineHeight: 21));

            if (!string.IsNullOrEmpty(phrase.ContextText))
            {
                var ctx = new TextBlock
                {
                    FontFamily = BodyFont,
                    FontSize = 12,
                    LineHeight = 19,
                    TextWrapping = TextWrapping.Wrap,
                    AllowFocusOnInteraction = false,
                    IsTextSelectionEnabled = false
                };
                ctx.Inlines.Add(new Run { Text = "本句中：", Foreground = PhraseTitleFg });
                ctx.Inlines.Add(new Run { Text = phrase.ContextText, Foreground = MutedBrush });
                body.Children.Add(ctx);
            }

            ContentStack.Children.Add(CreateAccentBox(PhraseBg, PhraseAccent, body));
        }

        // 5. Context box
        if (card.Context is { } context)
        {
            var body = new StackPanel { Spacing = 2, AllowFocusOnInteraction = false };
            body.Children.Add(CreateText(
                "本句中",
                12,
                context.IsPending ? MutedBrush : ReadyTitleFg,
                weight: FontWeights.SemiBold));
            body.Children.Add(CreateText(
                context.Text,
                13,
                context.IsPending ? MutedBrush : WhiteBrush,
                lineHeight: 21));

            ContentStack.Children.Add(CreateAccentBox(
                context.IsPending ? PendingBg : ReadyBg,
                context.IsPending ? NoteBrush : ReadyAccent,
                body));
        }

        // 6. Dictionary senses
        if (card.Senses.Count > 0)
        {
            var sensesStack = new StackPanel
            {
                Spacing = 2,
                Margin = new Thickness(0, 10, 0, 0),
                AllowFocusOnInteraction = false
            };
            for (var i = 0; i < card.Senses.Count; i++)
                sensesStack.Children.Add(CreateText($"{i + 1}. {card.Senses[i]}", 13, BodyBrush, lineHeight: 21));
            ContentStack.Children.Add(sensesStack);
        }

        // 7. Own senses
        if (card.Own is { } own && own.Senses.Count > 0)
        {
            var ownStack = new StackPanel
            {
                Spacing = 2,
                Margin = new Thickness(0, 8, 0, 0),
                AllowFocusOnInteraction = false
            };
            ownStack.Children.Add(CreateText($"{own.Word} 本身", 12, MutedBrush));
            for (var i = 0; i < own.Senses.Count; i++)
                ownStack.Children.Add(CreateText($"{i + 1}. {own.Senses[i]}", 13, BodyBrush, lineHeight: 21));
            ContentStack.Children.Add(ownStack);
        }

        // 8. Note
        if (!string.IsNullOrEmpty(card.Note))
        {
            ContentStack.Children.Add(CreateText(card.Note, 12, NoteBrush, new Thickness(0, 8, 0, 0)));
        }

        Visibility = Visibility.Visible;
    }

    public void FadeIn()
    {
        if (!FadePending)
            return;
        FadePending = false;
        if (Themes.Motion.IsReduced)
        {
            Opacity = 1;
            return;
        }
        var anim = new DoubleAnimation { From = 0, To = 1, Duration = new Duration(TimeSpan.FromMilliseconds(100)) };
        var storyboard = new Storyboard();
        Storyboard.SetTarget(anim, this);
        Storyboard.SetTargetProperty(anim, nameof(Opacity));
        storyboard.Children.Add(anim);
        storyboard.Begin();
    }

    public void Hide()
    {
        FadePending = false;
        Visibility = Visibility.Collapsed;
        ContentStack.Children.Clear();
    }

    private void OnCardPointerEntered(object sender, PointerRoutedEventArgs e) =>
        CardPointerEntered?.Invoke(this, EventArgs.Empty);

    private void OnCardPointerExited(object sender, PointerRoutedEventArgs e) =>
        CardPointerExited?.Invoke(this, EventArgs.Empty);

    private static Border CreateAccentBox(Brush background, Brush accent, UIElement content)
    {
        var grid = new Grid { AllowFocusOnInteraction = false };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var bar = new Border { Background = accent, AllowFocusOnInteraction = false };
        Grid.SetColumn(bar, 0);
        grid.Children.Add(bar);

        var bodyHost = new Border { Padding = new Thickness(10, 8, 10, 8), Child = content, AllowFocusOnInteraction = false };
        Grid.SetColumn(bodyHost, 1);
        grid.Children.Add(bodyHost);

        return new Border
        {
            Background = background,
            CornerRadius = new CornerRadius(6),
            Margin = new Thickness(0, 10, 0, 0),
            Child = grid,
            AllowFocusOnInteraction = false
        };
    }

    private static TextBlock CreateText(
        string text,
        double fontSize,
        Brush foreground,
        Thickness margin = default,
        double lineHeight = 0,
        global::Windows.UI.Text.FontWeight? weight = null)
    {
        var tb = new TextBlock
        {
            Text = text,
            FontFamily = BodyFont,
            FontSize = fontSize,
            Foreground = foreground,
            Margin = margin,
            TextWrapping = TextWrapping.Wrap,
            AllowFocusOnInteraction = false,
            IsTextSelectionEnabled = false
        };
        if (lineHeight > 0)
            tb.LineHeight = lineHeight;
        if (weight is { } w)
            tb.FontWeight = w;
        return tb;
    }
}
