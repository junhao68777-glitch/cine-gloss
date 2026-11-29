using System.Numerics;
using CineGloss.Presentation.Library;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace CineGloss.App.Windows.Controls;

public sealed partial class WideCard : UserControl
{
    public static readonly DependencyProperty ItemProperty = DependencyProperty.Register(
        nameof(Item), typeof(WideCardItem), typeof(WideCard),
        new PropertyMetadata(null, OnItemChanged));

    public event EventHandler<WideCardItem>? Activated;

    private bool hovered;
    private bool focused;

    public WideCard()
    {
        InitializeComponent();
        ThumbFrame.Shadow = new ThemeShadow();
        ActualThemeChanged += (_, _) => Render(Item);
    }

    public WideCardItem? Item
    {
        get => (WideCardItem?)GetValue(ItemProperty);
        set => SetValue(ItemProperty, value);
    }

    private static void OnItemChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((WideCard)d).Render(e.NewValue as WideCardItem);

    private void Render(WideCardItem? item)
    {
        if (item is null)
            return;

        TitleText.Text = item.Title;
        DetailText.Text = item.Detail;
        CardButton.SetValue(Microsoft.UI.Xaml.Automation.AutomationProperties.NameProperty, item.Title);

        if (!string.IsNullOrWhiteSpace(item.ImagePath))
        {
            ThumbImage.Source = new BitmapImage { DecodePixelWidth = 512, UriSource = new Uri(item.ImagePath) };
            ThumbImage.Visibility = Visibility.Visible;
            PlaceholderIcon.Visibility = Visibility.Collapsed;
        }
        else
        {
            ThumbImage.Source = null;
            ThumbImage.Visibility = Visibility.Collapsed;
            PlaceholderIcon.Visibility = Visibility.Visible;
        }

        if (item.Status is { } status)
        {
            StatusBadge.Background = PosterCard.ResolveToneBrush(this, status.Tone);
            StatusText.Text = status.Text;
            StatusBadge.Visibility = Visibility.Visible;
        }
        else
        {
            StatusBadge.Visibility = Visibility.Collapsed;
        }

        WatchProgress.Value = item.Progress;
        WatchProgress.Visibility = item.Progress > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateLift()
    {
        var active = hovered || focused;
        LiftTransform.Y = active ? -3 : 0;
        ThumbFrame.Translation = active ? new Vector3(0, 0, 16) : Vector3.Zero;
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
