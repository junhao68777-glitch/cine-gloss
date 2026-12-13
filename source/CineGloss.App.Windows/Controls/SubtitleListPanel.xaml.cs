using CineGloss.App.Windows.Input;
using Microsoft.UI.Dispatching;
using CineGloss.Presentation.Player.Subtitles;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace CineGloss.App.Windows.Controls;

public sealed partial class SubtitleListPanel : UserControl, IGamepadTarget
{
    private static Brush HighlightBrush => Themes.Palette.Brush("CgAccentSoftBrush");
    private static readonly SolidColorBrush TransparentBrush = new(Colors.Transparent);
    private static Brush TimeBrush => Themes.Palette.Brush("CgFaintBrush");
    private static Brush TextBrush => Themes.Palette.Brush("CgSubBrush");
    private static readonly SolidColorBrush WhiteBrush = new(Colors.White);
    private static Brush TranslationBrush => Themes.Palette.Brush("CgTranslationTextBrush");
    private static Brush StatusBrush => Themes.Palette.Brush("CgFaintBrush");
    private static Brush FallbackBrush => Themes.Palette.Brush("CgWarningBrush");

    private IReadOnlyList<SubtitleListItem> currentItems = [];
    private int? currentIndex;
    private bool pointerOver;

    private bool SuspendAutoScroll => pointerOver || (XamlRoot is { } root &&
        IsInside(FocusManager.GetFocusedElement(root) as DependencyObject, CueList));

    public event Action<int>? CueClicked;

    /// <summary>The close button in the sheet header was pressed.</summary>
    public event EventHandler? CloseRequested;

    public SubtitleListPanel()
    {
        InitializeComponent();
        Tabs.Items = ["字幕", "翻译"];
        Tabs.SelectedIndex = 0;
        Tabs.SelectionChanged += (_, _) => UpdateTabContent();
        RegisterPropertyChangedCallback(VisibilityProperty, (_, _) =>
        {
            if (Visibility == Visibility.Visible && currentIndex is { } index && !SuspendAutoScroll && CueList.Visibility == Visibility.Visible)
                ScrollToCenter(index, jump: true);
        });
    }

    public void SetItems(IReadOnlyList<SubtitleListItem> items)
    {
        if (ReferenceEquals(currentItems, items))
            return;
        currentItems = items;
        CueList.ItemsSource = items;
        if (currentIndex is { } idx)
            ApplyHighlight(null, idx);
    }

    public void SetCurrentIndex(int? index)
    {
        if (currentIndex == index)
            return;
        var previous = currentIndex;
        currentIndex = index;
        ApplyHighlight(previous, index);
        if (index is { } target && !SuspendAutoScroll && Visibility == Visibility.Visible && CueList.Visibility == Visibility.Visible)
            ScrollToCenter(target);
    }

    public TranslationPanel TranslationPanel => TranslationView;

    private bool TranslationSelected => Tabs.SelectedIndex == 1;

    internal void SetSource(string name, string tech)
    {
        ServerSourceName.Text = name;
        ServerSourceTech.Text = tech;
        ServerSource.Visibility = TranslationSelected ? Visibility.Collapsed : Visibility.Visible;
    }

    public void ShowTranslationTab()
    {
        Tabs.SelectedIndex = 1;
        UpdateTabContent();
    }

    public void SwitchTab(int delta)
    {
        if (delta == 0)
            return;
        Tabs.SelectedIndex = delta < 0 ? 0 : 1;
        UpdateTabContent();
    }

    public void FocusCurrentTab()
    {
        if (Visibility != Visibility.Visible)
            return;
        if (TranslationSelected)
        {
            UpdateLayout();
            TranslationView.FocusMainAction();
            return;
        }
        if (currentItems.Count == 0)
        {
            Tabs.Focus(0);
            return;
        }

        var items = currentItems;
        var index = currentIndex is { } current && current >= 0 && current < items.Count ? current : 0;
        if (CueList.ContainerFromIndex(index) is ListViewItem { IsLoaded: true } row && row.Focus(FocusState.Keyboard))
            return;

        CueList.ScrollIntoView(items[index]);
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            if (!IsLoaded || Visibility != Visibility.Visible || CueList.Visibility != Visibility.Visible ||
                !ReferenceEquals(items, currentItems) || !FocusDriver.IsGamepadInput())
                return;
            CueList.UpdateLayout();
            if (CueList.ContainerFromIndex(index) is ListViewItem container)
                container.Focus(FocusState.Keyboard);
        });
    }

    bool IGamepadTarget.TryConfirm(DependencyObject focused)
    {
        for (var element = focused; element is not null && element != CueList; element = VisualTreeHelper.GetParent(element))
        {
            if (element is not ListViewItem row)
                continue;
            var index = CueList.IndexFromContainer(row);
            if (index < 0 || index >= currentItems.Count)
                return false;
            CueClicked?.Invoke(currentItems[index].CueIndex);
            return true;
        }
        return false;
    }

    bool IGamepadTarget.TryMore(DependencyObject focused) => false;

    private static bool IsInside(DependencyObject? element, DependencyObject scope)
    {
        for (; element is not null; element = VisualTreeHelper.GetParent(element))
            if (element == scope)
                return true;
        return false;
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => CloseRequested?.Invoke(this, EventArgs.Empty);

    private void UpdateTabContent()
    {
        var showTranslation = TranslationSelected;
        CueList.Visibility = showTranslation ? Visibility.Collapsed : Visibility.Visible;
        ServerSource.Visibility = showTranslation || string.IsNullOrEmpty(ServerSourceName.Text) ? Visibility.Collapsed : Visibility.Visible;
        TranslationView.Visibility = showTranslation ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is SubtitleListItem item)
            CueClicked?.Invoke(item.CueIndex);
    }

    private void OnListPointerEntered(object sender, PointerRoutedEventArgs e) => pointerOver = true;
    private void OnListPointerExited(object sender, PointerRoutedEventArgs e) => pointerOver = false;

    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        // Rows and the highlight live on the template's Border root: the event only fires when the
        // ListView has an ItemTemplate, and ListViewItem.Background is not painted by the default template.
        if (args.InRecycleQueue || args.Item is not SubtitleListItem item ||
            args.ItemContainer is not ListViewItem { ContentTemplateRoot: Border root })
            return;

        var current = item.CueIndex == currentIndex;
        root.Background = current ? HighlightBrush : TransparentBrush;
        root.Child = BuildRow(item, current);
        args.Handled = true;
    }

    private static Grid BuildRow(SubtitleListItem item, bool current)
    {
        var grid = new Grid { ColumnSpacing = 10 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var time = new TextBlock
        {
            Text = item.StartText,
            FontSize = 12,
            Foreground = TimeBrush,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 2, 0, 0)
        };
        Grid.SetColumn(time, 0);
        grid.Children.Add(time);

        var textPanel = new StackPanel { Spacing = 2 };
        Grid.SetColumn(textPanel, 1);

        if (!string.IsNullOrEmpty(item.OriginalText))
        {
            textPanel.Children.Add(new TextBlock
            {
                Text = item.OriginalText,
                FontSize = 14,
                LineHeight = 21,
                Foreground = current ? WhiteBrush : TextBrush,
                TextWrapping = TextWrapping.Wrap
            });
        }
        if (item.Line.ShowFallbackTag)
        {
            textPanel.Children.Add(new TextBlock
            {
                Text = "未翻译，显示原文",
                FontSize = 11,
                Foreground = FallbackBrush
            });
        }
        if (!string.IsNullOrEmpty(item.Line.Translation))
        {
            textPanel.Children.Add(new TextBlock
            {
                Text = item.Line.Translation,
                FontSize = 13,
                Opacity = 0.85,
                Foreground = TranslationBrush,
                TextWrapping = TextWrapping.Wrap
            });
        }
        else if (!string.IsNullOrEmpty(item.Line.StatusText))
        {
            textPanel.Children.Add(new TextBlock
            {
                Text = item.Line.StatusText,
                FontSize = 12,
                Foreground = StatusBrush
            });
        }

        grid.Children.Add(textPanel);
        return grid;
    }

    private void ApplyHighlight(int? previous, int? next)
    {
        if (previous is { } prev && prev >= 0 && prev < currentItems.Count &&
            CueList.ContainerFromIndex(prev) is ListViewItem { ContentTemplateRoot: Border oldRoot })
        {
            oldRoot.Background = TransparentBrush;
            SetRowText(oldRoot, TextBrush);
        }

        if (next is { } curr && curr >= 0 && curr < currentItems.Count &&
            CueList.ContainerFromIndex(curr) is ListViewItem { ContentTemplateRoot: Border newRoot })
        {
            newRoot.Background = HighlightBrush;
            SetRowText(newRoot, WhiteBrush);
        }
    }

    /// <summary>The current row's original text is white; the others use the secondary color (UX-SUB-12).</summary>
    private static void SetRowText(Border root, Brush brush)
    {
        if (root.Child is Grid { Children.Count: > 1 } grid && grid.Children[1] is StackPanel { Children.Count: > 0 } text &&
            text.Children[0] is TextBlock { FontSize: 14 } original)
            original.Foreground = brush;
    }

    /// <summary>
    /// Centers the row. A row that is already laid out glides there from the current offset; otherwise
    /// (far seeks, or the panel just became visible) the list jumps to the row first and then centers it.
    /// </summary>
    private void ScrollToCenter(int index, bool jump = false)
    {
        if (index < 0 || index >= currentItems.Count)
            return;
        if (!jump && TryCenterRealized(index, animate: true))
            return;
        CueList.ScrollIntoView(currentItems[index], ScrollIntoViewAlignment.Leading);
        DispatcherQueue.TryEnqueue(() =>
        {
            if (SuspendAutoScroll || index != currentIndex || index >= currentItems.Count)
                return;
            // ScrollIntoView applies on the next layout pass; measure only after it has landed.
            CueList.UpdateLayout();
            TryCenterRealized(index, animate: false);
        });
    }

    private bool TryCenterRealized(int index, bool animate)
    {
        if (CueList.ContainerFromIndex(index) is not FrameworkElement container ||
            FindScrollViewer(CueList) is not { } scrollViewer)
            return false;
        var pos = container.TransformToVisual(scrollViewer).TransformPoint(new global::Windows.Foundation.Point(0, 0));
        var targetOffset = scrollViewer.VerticalOffset + pos.Y - (scrollViewer.ViewportHeight - container.ActualHeight) / 2.0;
        scrollViewer.ChangeView(null, Math.Max(0, targetOffset), null, disableAnimation: !animate);
        return true;
    }

    private static ScrollViewer? FindScrollViewer(DependencyObject root)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is ScrollViewer viewer)
                return viewer;
            if (FindScrollViewer(child) is { } nested)
                return nested;
        }
        return null;
    }
}
