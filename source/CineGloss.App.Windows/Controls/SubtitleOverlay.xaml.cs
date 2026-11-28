using CineGloss.Core.Abstractions;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Player.Subtitles;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.UI;

namespace CineGloss.App.Windows.Controls;

public sealed partial class SubtitleOverlay : UserControl
{
    private static readonly FontFamily OriginalFont = new("Segoe UI");
    private static readonly FontFamily TranslationFont = new("Microsoft YaHei UI");
    private static readonly SolidColorBrush WhiteBrush = new(Colors.White);
    private static readonly SolidColorBrush TranslationBrush = new(Color.FromArgb(0xFF, 0xFF, 0xE9, 0xA8));
    private static readonly SolidColorBrush StatusTextBrush = new(Color.FromArgb(0xFF, 0xB4, 0xB4, 0xBC));
    private static readonly SolidColorBrush StatusBgBrush = new(Color.FromArgb(0x8C, 0x00, 0x00, 0x00));
    private static readonly SolidColorBrush FallbackTextBrush = new(Color.FromArgb(0xFF, 0xF2, 0xB0, 0x40));
    private static readonly SolidColorBrush FallbackBgBrush = new(Color.FromArgb(0x99, 0x00, 0x00, 0x00));

    private IReadOnlyList<SubtitleLine> currentLines = [];
    private string? currentStatus;
    private SubtitleSettings currentStyle = new();
    private bool controlsVisible = true;
    private Storyboard? shiftAnimation;

    public SubtitleOverlay()
    {
        InitializeComponent();
    }

    public void SetLines(IReadOnlyList<SubtitleLine> lines)
    {
        if (ReferenceEquals(currentLines, lines))
            return;
        currentLines = lines;
        Rebuild();
    }

    public void SetStatus(string? statusText)
    {
        if (string.Equals(currentStatus, statusText, StringComparison.Ordinal))
            return;
        currentStatus = statusText;
        if (currentLines.Count == 0)
            Rebuild();
    }

    public void SetStyle(SubtitleSettings style)
    {
        if (currentStyle == style)
            return;
        currentStyle = style;
        var bottom = style.BottomOffset switch
        {
            SubtitleBottomOffset.Higher => 96,
            SubtitleBottomOffset.Highest => 144,
            _ => 48
        };
        Root.Margin = new Thickness(0, 0, 0, bottom);
        Rebuild();
    }

    public void SetMaxWidth(double videoWidth)
    {
        if (videoWidth > 0)
            Root.MaxWidth = videoWidth * 0.82;
    }

    public void SetControlsVisible(bool visible)
    {
        if (visible == controlsVisible)
            return;
        controlsVisible = visible;
        var targetY = visible ? -72.0 : 0.0;
        var anim = new DoubleAnimation
        {
            From = ShiftTransform.Y,
            To = targetY,
            Duration = new Duration(TimeSpan.FromMilliseconds(200))
        };
        var storyboard = new Storyboard();
        Storyboard.SetTarget(anim, ShiftTransform);
        Storyboard.SetTargetProperty(anim, nameof(TranslateTransform.Y));
        storyboard.Children.Add(anim);
        shiftAnimation?.Stop();
        shiftAnimation = storyboard;
        storyboard.Begin();
    }

    private void Rebuild()
    {
        LinesHost.Children.Clear();
        if (currentLines.Count == 0)
        {
            if (!string.IsNullOrEmpty(currentStatus))
                LinesHost.Children.Add(CreateStatusBadge(currentStatus));
            return;
        }

        var originalSize = OriginalFontSize(currentStyle.OriginalSize);
        var translationSize = TranslationFontSize(currentStyle.TranslationSize);

        foreach (var line in currentLines)
        {
            var container = new StackPanel { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Center };

            if (line.Words is { Count: > 0 } words)
            {
                var block = new TextBlock
                {
                    FontFamily = OriginalFont,
                    FontSize = originalSize,
                    FontWeight = FontWeights.SemiBold,
                    LineHeight = originalSize * 1.35,
                    LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                    Foreground = WhiteBrush,
                    TextAlignment = TextAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                foreach (var segment in words)
                {
                    if (segment.Kind == TextSegmentKind.LineBreak)
                        block.Inlines.Add(new LineBreak());
                    else
                        block.Inlines.Add(new Run { Text = segment.Text });
                }

                var shadowed = WrapWithShadow(block);
                if (line.ShowFallbackTag)
                {
                    var row = new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    row.Children.Add(shadowed);
                    row.Children.Add(new Border
                    {
                        Background = FallbackBgBrush,
                        CornerRadius = new CornerRadius(4),
                        Padding = new Thickness(6, 1, 6, 1),
                        Margin = new Thickness(8, 0, 0, 0),
                        VerticalAlignment = VerticalAlignment.Center,
                        Child = new TextBlock
                        {
                            Text = "未翻译，显示原文",
                            FontFamily = TranslationFont,
                            FontSize = 12,
                            Foreground = FallbackTextBrush
                        }
                    });
                    container.Children.Add(row);
                }
                else
                {
                    container.Children.Add(shadowed);
                }
            }

            if (!string.IsNullOrEmpty(line.Translation))
            {
                var size = line.TranslationUsesOriginalSize ? originalSize : translationSize;
                var block = new TextBlock
                {
                    Text = line.Translation,
                    FontFamily = TranslationFont,
                    FontSize = size,
                    LineHeight = size * 1.4,
                    LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                    Foreground = TranslationBrush,
                    TextAlignment = TextAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                container.Children.Add(WrapWithShadow(block));
            }
            else if (!string.IsNullOrEmpty(line.StatusText))
            {
                container.Children.Add(CreateStatusBadge(line.StatusText));
            }

            LinesHost.Children.Add(container);
        }
    }

    private static Grid WrapWithShadow(TextBlock text)
    {
        var shadowHost = new Grid();
        var grid = new Grid { HorizontalAlignment = HorizontalAlignment.Center };
        grid.Children.Add(shadowHost);
        grid.Children.Add(text);
        TextShadow.Attach(text, shadowHost);
        return grid;
    }

    private static Border CreateStatusBadge(string text) => new()
    {
        Background = StatusBgBrush,
        CornerRadius = new CornerRadius(6),
        Padding = new Thickness(10, 3, 10, 3),
        HorizontalAlignment = HorizontalAlignment.Center,
        Child = new TextBlock
        {
            Text = text,
            FontFamily = TranslationFont,
            FontSize = 16,
            Foreground = StatusTextBrush
        }
    };

    private static double OriginalFontSize(SubtitleTextSize size) => size switch
    {
        SubtitleTextSize.Small => 26,
        SubtitleTextSize.Large => 36,
        SubtitleTextSize.ExtraLarge => 42,
        _ => 30
    };

    private static double TranslationFontSize(SubtitleTextSize size) => size switch
    {
        SubtitleTextSize.Small => 21,
        SubtitleTextSize.Large => 30,
        SubtitleTextSize.ExtraLarge => 35,
        _ => 25
    };
}
