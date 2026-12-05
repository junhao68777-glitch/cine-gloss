using CineGloss.App.Windows.Themes;
using CineGloss.Presentation.Library;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace CineGloss.App.Windows.Controls;

public sealed partial class ShelfPager : UserControl
{
    public static readonly DependencyProperty TargetProperty = DependencyProperty.Register(
        nameof(Target), typeof(ScrollViewer), typeof(ShelfPager),
        new PropertyMetadata(null, (sender, _) => ((ShelfPager)sender).AttachTarget()));

    private ScrollViewer? viewer;
    private StackPanel? cards;
    private bool isLoaded;

    public ShelfPager()
    {
        InitializeComponent();
        Loaded += (_, _) => { isLoaded = true; AttachTarget(); };
        Unloaded += (_, _) => { isLoaded = false; AttachTarget(); };
    }

    public ScrollViewer? Target
    {
        get => (ScrollViewer?)GetValue(TargetProperty);
        set => SetValue(TargetProperty, value);
    }

    private void AttachTarget()
    {
        if (viewer is not null)
        {
            viewer.ViewChanged -= OnViewChanged;
            viewer.SizeChanged -= OnSizeChanged;
        }
        if (cards is not null)
        {
            cards.PointerWheelChanged -= OnWheel;
            cards.SizeChanged -= OnSizeChanged;
        }

        viewer = isLoaded ? Target : null;
        cards = viewer?.Content as StackPanel;
        if (viewer is not null)
        {
            viewer.ViewChanged += OnViewChanged;
            viewer.SizeChanged += OnSizeChanged;
        }
        if (cards is not null)
        {
            cards.PointerWheelChanged += OnWheel;
            cards.SizeChanged += OnSizeChanged;
        }
        UpdateButtons();
    }

    private void OnViewChanged(object? sender, ScrollViewerViewChangedEventArgs e) => UpdateButtons();
    private void OnSizeChanged(object sender, SizeChangedEventArgs e) => UpdateButtons();

    private void UpdateButtons()
    {
        if (viewer is not { } scroll || scroll.ScrollableWidth <= 1)
        {
            Buttons.Visibility = Visibility.Collapsed;
            return;
        }
        Buttons.Visibility = Visibility.Visible;
        PreviousButton.IsEnabled = scroll.HorizontalOffset > 1;
        NextButton.IsEnabled = scroll.HorizontalOffset < scroll.ScrollableWidth - 1;
    }

    private void OnPreviousClick(object sender, RoutedEventArgs e) => MovePage(next: false);
    private void OnNextClick(object sender, RoutedEventArgs e) => MovePage(next: true);

    private void MovePage(bool next)
    {
        if (viewer is not { } scroll || cards is not { } content)
            return;
        var positions = new List<ShelfCard>(content.Children.Count);
        foreach (var card in content.Children.OfType<FrameworkElement>().Where(card => card.Visibility == Visibility.Visible))
        {
            var left = card.TransformToVisual(content).TransformPoint(new global::Windows.Foundation.Point()).X;
            positions.Add(new ShelfCard(left, card.ActualWidth));
        }
        var offset = next
            ? ShelfPaging.Next(positions, scroll.HorizontalOffset, scroll.ViewportWidth, content.Padding.Left, scroll.ScrollableWidth)
            : ShelfPaging.Previous(positions, scroll.HorizontalOffset, scroll.ViewportWidth, content.Padding.Left);
        scroll.ChangeView(offset, null, null, disableAnimation: Motion.IsReduced);
    }

    private void OnWheel(object sender, PointerRoutedEventArgs e)
    {
        if (viewer is not { } scroll)
            return;
        var wheel = e.GetCurrentPoint(scroll).Properties;
        if (wheel.IsHorizontalMouseWheel)
            return;
        if (e.KeyModifiers.HasFlag(VirtualKeyModifiers.Shift))
        {
            var horizontal = Math.Clamp(scroll.HorizontalOffset - wheel.MouseWheelDelta, 0, scroll.ScrollableWidth);
            scroll.ChangeView(horizontal, null, null, disableAnimation: Motion.IsReduced);
            e.Handled = true;
            return;
        }
        for (var parent = VisualTreeHelper.GetParent(scroll); parent is not null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is not ScrollViewer outer)
                continue;
            var vertical = Math.Clamp(outer.VerticalOffset - wheel.MouseWheelDelta, 0, outer.ScrollableHeight);
            outer.ChangeView(null, vertical, null, disableAnimation: Motion.IsReduced);
            e.Handled = true;
            return;
        }
    }
}
