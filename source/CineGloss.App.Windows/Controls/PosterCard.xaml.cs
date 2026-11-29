using System.Numerics;
using CineGloss.App.Windows.Themes;
using CineGloss.Presentation.Library;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace CineGloss.App.Windows.Controls;

public sealed partial class PosterCard : UserControl
{
    public static readonly DependencyProperty ItemProperty = DependencyProperty.Register(
        nameof(Item), typeof(PosterCardItem), typeof(PosterCard),
        new PropertyMetadata(null, OnItemChanged));

    public event EventHandler<PosterCardItem>? Activated;

    private bool hovered;
    private bool focused;

    public PosterCard()
    {
        InitializeComponent();
        PosterFrame.Shadow = new ThemeShadow();
        ActualThemeChanged += (_, _) => Render(Item);
    }

    public PosterCardItem? Item
    {
        get => (PosterCardItem?)GetValue(ItemProperty);
        set => SetValue(ItemProperty, value);
    }

    private static void OnItemChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((PosterCard)d).Render(e.NewValue as PosterCardItem);

    private void Render(PosterCardItem? item)
    {
        if (item is null)
            return;

        TitleText.Text = item.Title;
        SubtitleText.Text = item.Subtitle;
        PlaceholderText.Text = string.IsNullOrWhiteSpace(item.Title) ? "?" : item.Title[..1];
        CardButton.SetValue(Microsoft.UI.Xaml.Automation.AutomationProperties.NameProperty, item.Title);

        if (!string.IsNullOrWhiteSpace(item.ImagePath))
        {
            var bitmap = new BitmapImage { DecodePixelWidth = 256, UriSource = new Uri(item.ImagePath) };
            PosterImage.Source = bitmap;
            PosterImage.Visibility = Visibility.Visible;
            PlaceholderText.Visibility = Visibility.Collapsed;
        }
        else
        {
            PosterImage.Source = null;
            PosterImage.Visibility = Visibility.Collapsed;
            PlaceholderText.Visibility = Visibility.Visible;
        }

        if (item.Status is { } status)
        {
            StatusBadge.Background = ResolveToneBrush(this, status.Tone);
            StatusText.Text = status.Text;
            StatusBadge.Visibility = Visibility.Visible;
        }
        else
        {
            StatusBadge.Visibility = Visibility.Collapsed;
        }

        if (!string.IsNullOrWhiteSpace(item.RatingText))
        {
            RatingText.Text = item.RatingText;
            RatingBadge.Visibility = Visibility.Visible;
        }
        else
        {
            RatingBadge.Visibility = Visibility.Collapsed;
        }
    }

    internal static Brush ResolveToneBrush(FrameworkElement scope, StatusTone tone)
    {
        var key = tone switch
        {
            StatusTone.Success => "BrowseSuccessBrush",
            StatusTone.Warning => "BrowseWarningBrush",
            StatusTone.Accent => "BrowseAccentBrush",
            _ => "BrowseHoverBrush"
        };
        return BrowseBrushes.Get(scope, key);
    }

    private void UpdateLift()
    {
        var active = hovered || focused;
        LiftTransform.Y = active ? -3 : 0;
        PosterFrame.Translation = active ? new Vector3(0, 0, 16) : Vector3.Zero;
    }

    private void OnPointerEntered(object sender, PointerRoutedEventArgs e) { hovered = true; UpdateLift(); }
    private void OnPointerExited(object sender, PointerRoutedEventArgs e) { hovered = false; UpdateLift(); }
    private void OnGotFocus(object sender, RoutedEventArgs e) { focused = true; UpdateLift(); }
    private void OnLostFocus(object sender, RoutedEventArgs e) { focused = false; UpdateLift(); }

    private void OnClick(object sender, RoutedEventArgs e)
    {
        if (Item is { } item)
            Activated?.Invoke(this, item);
    }
}
