using CineGloss.Presentation.Library;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace CineGloss.App.Windows.Controls;

/// <summary>Poster card: 168px wide in rows, stretched in the walls; the picture keeps 2:3.</summary>
public sealed partial class PosterCard : UserControl
{
    public const double RowWidth = 168;

    public static readonly DependencyProperty ItemProperty = DependencyProperty.Register(
        nameof(Item), typeof(PosterCardItem), typeof(PosterCard),
        new PropertyMetadata(null, OnItemChanged));

    public event EventHandler<PosterCardItem>? Activated;

    public PosterCard()
    {
        InitializeComponent();
        _ = new CardEffects(CardButton, ArtHost, Art, Sheen, FocusRing, tilts: true);
        ArtHost.SizeChanged += (_, e) =>
        {
            if (e.NewSize.Width != e.PreviousSize.Width)
                Art.Height = Math.Round(e.NewSize.Width * 1.5);
        };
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
        PlaceholderText.Text = item.Title.ToUpperInvariant();
        CardButton.SetValue(Microsoft.UI.Xaml.Automation.AutomationProperties.NameProperty, item.Title);

        if (!string.IsNullOrWhiteSpace(item.ImagePath))
        {
            PosterImage.Source = new BitmapImage { DecodePixelWidth = 342, UriSource = new Uri(item.ImagePath) };
            PosterImage.Visibility = Visibility.Visible;
            PlaceholderText.Visibility = Visibility.Collapsed;
        }
        else
        {
            PosterImage.Source = null;
            PosterImage.Visibility = Visibility.Collapsed;
            PlaceholderText.Visibility = Visibility.Visible;
        }

        PosterImage.Opacity = item.IsOffline ? 0.45 : 1;
        PlaceholderText.Opacity = item.IsOffline ? 0.45 : 1;
        Badge.Status = item.IsOffline ? new StatusTag("离线", StatusTone.Warning) : item.Status;
        if (!string.IsNullOrWhiteSpace(item.RatingText))
        {
            RatingText.Text = "★ " + item.RatingText;
            RatingBadge.Visibility = Visibility.Visible;
        }
        else
        {
            RatingBadge.Visibility = Visibility.Collapsed;
        }
    }

    private void OnClick(object sender, RoutedEventArgs e)
    {
        if (Item is { } item)
            Activated?.Invoke(this, item);
    }
}
