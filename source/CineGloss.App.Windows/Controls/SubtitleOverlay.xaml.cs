using CineGloss.Core.Abstractions;
using CineGloss.Core.Input;
using CineGloss.Core.Lexicon;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Player.Lookup;
using CineGloss.Presentation.Player.Subtitles;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Foundation;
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
    private static readonly SolidColorBrush HighlightBrush = new(Colors.White);
    private const double HighlightPointedOpacity = 0.18;
    private const double HighlightCardOpacity = 0.24;
    private const double InteractionMargin = 24;
    private const double TranslationAreaMargin = 8;
    private const float BlurRadius = 12f;
    private static readonly TimeSpan RevealDuration = TimeSpan.FromMilliseconds(150);
    private static readonly SolidColorBrush KaoyanBrush = new(Color.FromArgb(0xFF, 0xFF, 0x9F, 0x43));
    private static readonly SolidColorBrush Cet6Brush = new(Color.FromArgb(0xFF, 0x4F, 0xB3, 0xFF));
    private const double UnderlineOffsetFactor = 1.32;

    private readonly List<(WordRef Word, TextBlock Block, Run Run)> wordRuns = [];
    private readonly List<Border> underlineRects = [];
    private readonly List<BlurredTranslation> blurredTranslations = [];
    private HashSet<int> previouslyBlurred = [];
    private int? pointedTranslation;
    private IReadOnlyList<(WordRef Word, Rect Bounds)> wordBoxes = [];
    private IReadOnlyList<(WordRef Word, Rect Area)> hitAreas = [];
    private IReadOnlyList<SubtitleLine> currentLines = [];
    private Func<SubtitleLine, IReadOnlyList<ExamMark>?>? markProvider;
    private string? currentStatus;
    private SubtitleSettings currentStyle = new();
    private WordSpan? highlightSpan;
    private bool highlightStrong;
    private Border? highlightRect;
    private bool boxesDirty;
    private bool controlsVisible = true;
    private double extraBottom;
    private Storyboard? shiftAnimation;

    public SubtitleOverlay()
    {
        InitializeComponent();
        LayoutUpdated += OnLayoutUpdated;
        SizeChanged += (_, _) => boxesDirty = true;
    }

    public UIElement WordRoot => Root;
    public IReadOnlyList<(WordRef Word, Rect Bounds)> WordBoxes => wordBoxes;

    /// <summary>Pointing areas of <see cref="WordBoxes"/> (same order, same coordinates), see <see cref="WordHitAreas"/>.</summary>
    public IReadOnlyList<(WordRef Word, Rect Area)> HitAreas => hitAreas;

    /// <summary>
    /// The subtitle area in <see cref="WordRoot"/> coordinates: the lines plus 24 px on every side; null without subtitles.
    /// </summary>
    public Rect? InteractionBounds
    {
        get
        {
            if (currentLines.Count == 0 || LinesHost.ActualWidth <= 0 || LinesHost.ActualHeight <= 0)
                return null;
            var bounds = LinesHost.TransformToVisual(Root).TransformBounds(new Rect(0, 0, LinesHost.ActualWidth, LinesHost.ActualHeight));
            return new Rect(bounds.Left - InteractionMargin, bounds.Top - InteractionMargin,
                bounds.Width + 2 * InteractionMargin, bounds.Height + 2 * InteractionMargin);
        }
    }

    /// <summary>Blurred translation lines in <see cref="WordRoot"/> coordinates, already grown by 8 px.</summary>
    public IReadOnlyList<(int CueIndex, Rect Area)> TranslationAreas
    {
        get
        {
            var areas = new List<(int, Rect)>(blurredTranslations.Count);
            foreach (var entry in blurredTranslations)
            {
                if (entry.Host.ActualWidth <= 0)
                    continue;
                var bounds = entry.Host.TransformToVisual(Root).TransformBounds(new Rect(0, 0, entry.Host.ActualWidth, entry.Host.ActualHeight));
                areas.Add((entry.CueIndex, new Rect(bounds.Left - TranslationAreaMargin, bounds.Top - TranslationAreaMargin,
                    bounds.Width + 2 * TranslationAreaMargin, bounds.Height + 2 * TranslationAreaMargin)));
            }
            return areas;
        }
    }

    /// <summary>Reveals the blurred translation of one cue while it is pointed at; null blurs them all again.</summary>
    public void SetPointedTranslation(int? cueIndex)
    {
        if (cueIndex == pointedTranslation)
            return;
        pointedTranslation = cueIndex;
        foreach (var entry in blurredTranslations)
            SetRevealed(entry, entry.CueIndex == cueIndex, animate: true);
    }

    public event EventHandler? WordBoxesChanged;
    public event EventHandler? Shifted;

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
        ApplyBottomMargin();
        Rebuild();
    }

    /// <summary>Extra space below the subtitles, e.g. for the cue strip that stays on screen.</summary>
    public void SetExtraBottom(double value)
    {
        if (value == extraBottom)
            return;
        extraBottom = value;
        ApplyBottomMargin();
        boxesDirty = wordRuns.Count > 0;
    }

    private void ApplyBottomMargin()
    {
        var bottom = currentStyle.BottomOffset switch
        {
            SubtitleBottomOffset.Higher => 96,
            SubtitleBottomOffset.Highest => 144,
            _ => 64
        };
        Root.Margin = new Thickness(0, 0, 0, bottom + extraBottom);
    }

    public void SetMaxWidth(double videoWidth)
    {
        if (videoWidth > 0)
        {
            Root.MaxWidth = videoWidth * 0.82;
            boxesDirty = true;
        }
    }

    /// <summary>Height the control card covers at the bottom of the video, including its gap (UX-PLY-02/03).</summary>
    public double ControlsReserve { get; set; }

    /// <summary>How far the subtitles rise so their bottom clears the control card.</summary>
    private double RaisedShift()
    {
        var resting = Root.Margin.Bottom;
        return ControlsReserve > 0 ? Math.Max(0, ControlsReserve + 18 - resting) : 56;
    }

    public void SetControlsVisible(bool visible)
    {
        if (visible == controlsVisible)
            return;
        controlsVisible = visible;
        var targetY = visible ? -RaisedShift() : 0.0;
        shiftAnimation?.Stop();
        shiftAnimation = null;
        if (Themes.Motion.IsReduced)
        {
            ShiftTransform.Y = targetY;
            Shifted?.Invoke(this, EventArgs.Empty);
            return;
        }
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
        storyboard.Completed += (_, _) => Shifted?.Invoke(this, EventArgs.Empty);
        shiftAnimation = storyboard;
        storyboard.Begin();
    }

    public WordRef? HitTest(Point inRoot)
    {
        var areas = hitAreas.Select(area => ToBox(area.Area)).ToArray();
        return WordHitAreas.Find(inRoot.X, inRoot.Y, areas) is { } index ? hitAreas[index].Word : null;
    }

    public Rect? BoundsOf(WordSpan span)
    {
        Rect? union = null;
        foreach (var (word, bounds) in wordBoxes)
        {
            if (word.CueIndex != span.CueIndex || word.WordIndex < span.FirstWord || word.WordIndex > span.LastWord)
                continue;
            if (union is { } existing)
            {
                var left = Math.Min(existing.Left, bounds.Left);
                var top = Math.Min(existing.Top, bounds.Top);
                var right = Math.Max(existing.Right, bounds.Right);
                var bottom = Math.Max(existing.Bottom, bounds.Bottom);
                union = new Rect(left, top, right - left, bottom - top);
            }
            else
            {
                union = bounds;
            }
        }
        return union;
    }

    public Rect? PrimaryOriginalBounds()
    {
        if (wordBoxes.Count == 0)
            return null;
        var cueIndex = wordBoxes[0].Word.CueIndex;
        Rect? union = null;
        foreach (var (word, bounds) in wordBoxes)
        {
            if (word.CueIndex != cueIndex)
                continue;
            if (union is { } existing)
            {
                var left = Math.Min(existing.Left, bounds.Left);
                var top = Math.Min(existing.Top, bounds.Top);
                var right = Math.Max(existing.Right, bounds.Right);
                var bottom = Math.Max(existing.Bottom, bounds.Bottom);
                union = new Rect(left, top, right - left, bottom - top);
            }
            else
            {
                union = bounds;
            }
        }
        return union;
    }

    /// <summary>Highlights a word span: faint while pointed at, stronger while its card is open.</summary>
    public void SetHighlight(WordSpan? span, bool strong)
    {
        if (span == highlightSpan && strong == highlightStrong)
            return;
        var isNew = span != highlightSpan;
        highlightSpan = span;
        highlightStrong = strong;
        if (!isNew && highlightRect is not null)
        {
            highlightRect.Opacity = strong ? HighlightCardOpacity : HighlightPointedOpacity;
            return;
        }
        RedrawHighlight(fadeIn: true);
    }

    public void SetMarkProvider(Func<SubtitleLine, IReadOnlyList<ExamMark>?> provider)
    {
        markProvider = provider;
        RefreshMarks();
    }

    public void RefreshMarks() => RedrawUnderlines();

    private void Rebuild()
    {
        LinesHost.Children.Clear();
        wordRuns.Clear();
        wordBoxes = [];
        hitAreas = [];
        var wasBlurred = previouslyBlurred;
        previouslyBlurred = [];
        blurredTranslations.Clear();
        ClearHighlightVisual();
        ClearUnderlineVisuals();

        if (currentLines.Count == 0)
        {
            boxesDirty = false;
            if (!string.IsNullOrEmpty(currentStatus))
                LinesHost.Children.Add(CreateStatusBadge(currentStatus));
            WordBoxesChanged?.Invoke(this, EventArgs.Empty);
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
                var wordIndex = 0;
                foreach (var segment in words)
                {
                    if (segment.Kind == TextSegmentKind.LineBreak)
                    {
                        block.Inlines.Add(new LineBreak());
                    }
                    else
                    {
                        var run = new Run { Text = segment.Text };
                        block.Inlines.Add(run);
                        if (segment.Kind == TextSegmentKind.Word)
                            wordRuns.Add((new WordRef(line.CueIndex, wordIndex++), block, run));
                    }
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
                if (line.TranslationBlurred)
                {
                    container.Children.Add(WrapBlurred(line.CueIndex, block));
                    previouslyBlurred.Add(line.CueIndex);
                }
                else
                {
                    container.Children.Add(WrapWithShadow(block));
                    // Revealed by key: fade in from the blur rather than popping in.
                    if (wasBlurred.Contains(line.CueIndex) && !Themes.Motion.IsReduced)
                        Animate(ElementCompositionPreview.GetElementVisual(block), 0f, 1f);
                }
            }
            else if (!string.IsNullOrEmpty(line.StatusText))
            {
                container.Children.Add(CreateStatusBadge(line.StatusText));
            }

            LinesHost.Children.Add(container);
        }

        boxesDirty = wordRuns.Count > 0;
        if (!boxesDirty)
            WordBoxesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnLayoutUpdated(object? sender, object e)
    {
        if (!boxesDirty || wordRuns.Count == 0 || LinesHost.ActualWidth <= 0)
            return;

        boxesDirty = false;
        var boxes = new List<(WordRef Word, Rect Bounds)>(wordRuns.Count);
        foreach (var (word, block, run) in wordRuns)
        {
            if (block.ActualWidth <= 0)
                continue;
            var startRect = run.ContentStart.GetCharacterRect(LogicalDirection.Forward);
            var endRect = run.ContentEnd.GetCharacterRect(LogicalDirection.Backward);
            var width = endRect.Right - startRect.Left;
            if (width <= 0)
            {
                var altEnd = run.ContentEnd.GetCharacterRect(LogicalDirection.Forward);
                width = altEnd.Left - startRect.Left;
            }
            if (width <= 0 || startRect.Height <= 0)
                continue;

            var local = new Rect(startRect.Left, startRect.Top, width, startRect.Height);
            var inRoot = block.TransformToVisual(Root).TransformBounds(local);
            boxes.Add((word, inRoot));
        }

        wordBoxes = boxes;
        var areas = WordHitAreas.Build(boxes.Select(box => ToBox(box.Bounds)).ToArray());
        hitAreas = boxes.Select((box, i) => (box.Word, new Rect(areas[i].Left, areas[i].Top,
            areas[i].Right - areas[i].Left, areas[i].Bottom - areas[i].Top))).ToArray();
        RedrawHighlight();
        RedrawUnderlines();
        WordBoxesChanged?.Invoke(this, EventArgs.Empty);
    }

    private static CursorBox ToBox(Rect rect) => new(rect.Left, rect.Top, rect.Right, rect.Bottom);

    private void RedrawHighlight(bool fadeIn = false)
    {
        ClearHighlightVisual();
        if (highlightSpan is not { } span || BoundsOf(span) is not { } bounds)
            return;

        var opacity = highlightStrong ? HighlightCardOpacity : HighlightPointedOpacity;
        var rect = new Border
        {
            Background = HighlightBrush,
            CornerRadius = new CornerRadius(7),
            Width = bounds.Width + 10,
            Height = bounds.Height,
            Opacity = opacity,
            IsHitTestVisible = false
        };
        Canvas.SetLeft(rect, bounds.Left - 5);
        Canvas.SetTop(rect, bounds.Top);
        WordLayer.Children.Insert(0, rect);
        highlightRect = rect;

        if (fadeIn && !Themes.Motion.IsReduced)
        {
            var anim = new DoubleAnimation
            {
                From = 0,
                To = opacity,
                Duration = new Duration(TimeSpan.FromMilliseconds(100))
            };
            var storyboard = new Storyboard();
            Storyboard.SetTarget(anim, rect);
            Storyboard.SetTargetProperty(anim, nameof(Opacity));
            storyboard.Children.Add(anim);
            storyboard.Begin();
        }
    }

    private void ClearHighlightVisual()
    {
        if (highlightRect is not null)
        {
            WordLayer.Children.Remove(highlightRect);
            highlightRect = null;
        }
    }

    private void RedrawUnderlines()
    {
        ClearUnderlineVisuals();
        if (markProvider is null || wordBoxes.Count == 0 || currentLines.Count == 0)
            return;

        Dictionary<int, IReadOnlyList<ExamMark>>? marksByCue = null;
        foreach (var line in currentLines)
        {
            if (line.Words is null)
                continue;
            var marks = markProvider(line);
            if (marks is { Count: > 0 })
            {
                marksByCue ??= [];
                marksByCue[line.CueIndex] = marks;
            }
        }
        if (marksByCue is null)
            return;

        var yOffset = OriginalFontSize(currentStyle.OriginalSize) * UnderlineOffsetFactor;
        foreach (var (word, bounds) in wordBoxes)
        {
            if (!marksByCue.TryGetValue(word.CueIndex, out var marks) || word.WordIndex < 0 || word.WordIndex >= marks.Count)
                continue;
            var brush = marks[word.WordIndex] switch
            {
                ExamMark.Kaoyan => KaoyanBrush,
                ExamMark.Cet6 => Cet6Brush,
                _ => null
            };
            if (brush is null)
                continue;

            var rect = new Border
            {
                Background = brush,
                Width = bounds.Width,
                Height = 3,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(rect, bounds.Left);
            Canvas.SetTop(rect, bounds.Top + yOffset);
            WordLayer.Children.Add(rect);
            underlineRects.Add(rect);
        }
    }

    private void ClearUnderlineVisuals()
    {
        if (underlineRects.Count == 0)
            return;
        foreach (var rect in underlineRects)
            WordLayer.Children.Remove(rect);
        underlineRects.Clear();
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

    private Grid WrapBlurred(int cueIndex, TextBlock text)
    {
        var shadowHost = new Grid();
        var blurHost = new Grid();
        var grid = new Grid { HorizontalAlignment = HorizontalAlignment.Center };
        grid.Children.Add(blurHost);
        grid.Children.Add(shadowHost);
        grid.Children.Add(text);
        var outline = TextShadow.Attach(text, shadowHost);
        var blur = TextShadow.AttachBlur(text, blurHost, TranslationBrush.Color, BlurRadius);
        var entry = new BlurredTranslation(cueIndex, grid, ElementCompositionPreview.GetElementVisual(text), outline, blur);
        blurredTranslations.Add(entry);
        SetRevealed(entry, cueIndex == pointedTranslation, animate: false);
        return grid;
    }

    private static void SetRevealed(BlurredTranslation entry, bool revealed, bool animate)
    {
        var clear = revealed ? 1f : 0f;
        animate &= !Themes.Motion.IsReduced;
        foreach (var (visual, target) in new[] { (entry.Text, clear), (entry.Outline, clear), (entry.Blur, 1f - clear) })
        {
            if (animate)
                Animate(visual, visual.Opacity, target);
            else
                visual.Opacity = target;
        }
    }

    private static void Animate(Visual visual, float from, float to)
    {
        var animation = visual.Compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(0f, from);
        animation.InsertKeyFrame(1f, to);
        animation.Duration = RevealDuration;
        visual.Opacity = to;
        visual.StartAnimation(nameof(Visual.Opacity), animation);
    }

    private sealed record BlurredTranslation(int CueIndex, FrameworkElement Host, Visual Text, Visual Outline, Visual Blur);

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
