using CineGloss.Presentation.Library;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace CineGloss.App.Windows.Controls;

public enum WideCardLayout
{
    /// <summary>Title and details under the picture, then the episode overview (detail page).</summary>
    Episode,
    /// <summary>Title and episode on the picture, the footer ("剩 xx 分钟") underneath (home "继续观看").</summary>
    Overlay
}

/// <summary>16:9 card for episodes, files and continue-watching items.</summary>
public sealed partial class WideCard : UserControl
{
    public const double OverlayWidth = 300;
    public const double EpisodeWidth = 320;

    public static readonly DependencyProperty ItemProperty = DependencyProperty.Register(
        nameof(Item), typeof(WideCardItem), typeof(WideCard),
        new PropertyMetadata(null, OnItemChanged));

    public event EventHandler<WideCardItem>? Activated;

    private WideCardLayout layout;

    public WideCard()
    {
        InitializeComponent();
        _ = new CardEffects(CardButton, ArtHost, Art, Sheen, FocusRing, tilts: false);
        ArtHost.SizeChanged += (_, e) =>
        {
            if (e.NewSize.Width != e.PreviousSize.Width)
                Art.Height = Math.Round(e.NewSize.Width * 9 / 16);
        };
    }

    public WideCardItem? Item
    {
        get => (WideCardItem?)GetValue(ItemProperty);
        set => SetValue(ItemProperty, value);
    }

    public WideCardLayout Layout
    {
        get => layout;
        set
        {
            layout = value;
            Render(Item);
        }
    }

    private static void OnItemChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((WideCard)d).Render(e.NewValue as WideCardItem);

    private void Render(WideCardItem? item)
    {
        if (item is null)
            return;

        CardButton.SetValue(Microsoft.UI.Xaml.Automation.AutomationProperties.NameProperty, item.Title);
        var overlay = layout == WideCardLayout.Overlay;
        OverlayText.Visibility = overlay ? Visibility.Visible : Visibility.Collapsed;
        OverlayTitle.Text = item.Title;
        OverlayDetail.Text = item.Detail;
        OverlayDetail.Visibility = string.IsNullOrEmpty(item.Detail) ? Visibility.Collapsed : Visibility.Visible;

        // Overlay cards keep only the footer under the picture; episode cards show title, details and overview.
        TitleText.Text = overlay ? item.Footer ?? "" : item.Title;
        TitleText.Margin = new Thickness(0, overlay ? 10 : 12, 0, 0);
        TitleText.FontSize = overlay ? 12 : 14;
        TitleText.FontWeight = overlay ? Microsoft.UI.Text.FontWeights.Normal : Microsoft.UI.Text.FontWeights.SemiBold;
        TitleText.Foreground = Themes.Palette.Brush(overlay ? "CgFaintBrush" : "CgTextBrush");
        TitleText.Visibility = string.IsNullOrEmpty(TitleText.Text) ? Visibility.Collapsed : Visibility.Visible;
        DetailText.Text = item.Detail;
        DetailText.Visibility = overlay || string.IsNullOrEmpty(item.Detail) ? Visibility.Collapsed : Visibility.Visible;
        OverviewText.Text = item.Overview ?? "";
        OverviewText.Visibility = overlay || string.IsNullOrWhiteSpace(item.Overview) ? Visibility.Collapsed : Visibility.Visible;

        if (!string.IsNullOrWhiteSpace(item.ImagePath))
        {
            ThumbImage.Source = new BitmapImage { DecodePixelWidth = 640, UriSource = new Uri(item.ImagePath) };
            ThumbImage.Visibility = Visibility.Visible;
            PlaceholderIcon.Visibility = Visibility.Collapsed;
        }
        else
        {
            ThumbImage.Source = null;
            ThumbImage.Visibility = Visibility.Collapsed;
            PlaceholderIcon.Visibility = Visibility.Visible;
        }

        ThumbImage.Opacity = item.IsOffline ? 0.45 : 1;
        PlaceholderIcon.Opacity = item.IsOffline ? 0.45 : 1;
        Badge.Status = item.IsOffline ? new StatusTag("离线", StatusTone.Warning) : item.Status;
        var progress = Math.Clamp(item.Progress, 0, 1);
        ProgressDone.Width = new GridLength(progress, GridUnitType.Star);
        ProgressRest.Width = new GridLength(1 - progress, GridUnitType.Star);
        ProgressTrack.Visibility = progress > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnClick(object sender, RoutedEventArgs e)
    {
        if (Item is { } item)
            Activated?.Invoke(this, item);
    }
}
