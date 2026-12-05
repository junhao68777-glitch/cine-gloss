using CineGloss.App.Windows.Input;
using CineGloss.App.Windows.Themes;
using CineGloss.Presentation.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Windows.System;

namespace CineGloss.App.Windows.Controls;

public enum DropdownMark { None, Green, Amber, BluePulse, Grey }

public sealed record DropdownItem(string Label, string? Aside = null, DropdownMark Mark = DropdownMark.None,
    object? Value = null, string? TriggerLabel = null, bool SeparatorBefore = false);

public sealed partial class DropdownBox : UserControl
{
    private const double RowHeight = 36;
    private IReadOnlyList<DropdownItem> items = [];
    private int selectedIndex = -1;
    private string? header;
    private string? placeholderText;
    private bool canOpen = true;
    private bool isLocked;
    private bool isOpen;
    private readonly List<Button> rowButtons = [];

    public DropdownBox()
    {
        InitializeComponent();
        FocusDriver.Track(Menu);
        UpdateTrigger();
    }

    public IReadOnlyList<DropdownItem> Items
    {
        get => items;
        set
        {
            if (items.SequenceEqual(value))
                return;
            items = value;
            UpdateTrigger();
            if (isOpen)
                RenderRows();
        }
    }

    public int SelectedIndex
    {
        get => selectedIndex;
        set
        {
            if (selectedIndex == value)
                return;
            selectedIndex = value;
            UpdateTrigger();
            if (isOpen)
                RenderRows();
        }
    }

    public DropdownItem? SelectedItem => SelectedIndex >= 0 && SelectedIndex < Items.Count ? Items[SelectedIndex] : null;

    public string? Header
    {
        get => header;
        set { header = value; UpdateTrigger(); }
    }

    public bool CanOpen
    {
        get => canOpen;
        set { canOpen = value; UpdateTrigger(); }
    }

    public bool IsLocked
    {
        get => isLocked;
        set { isLocked = value; UpdateTrigger(); }
    }

    public string? MenuNote
    {
        get => NoteText.Text;
        set
        {
            NoteText.Text = value ?? "";
            NoteText.Visibility = string.IsNullOrWhiteSpace(value) ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    public string? InputPlaceholder { get; set; }

    public string? PlaceholderText
    {
        get => placeholderText;
        set { placeholderText = value; UpdateTrigger(); }
    }

    public event EventHandler? SelectionChanged;
    public event EventHandler? Opening;
    public event EventHandler<string>? TextSubmitted;

    private void UpdateTrigger()
    {
        HeaderText.Text = Header ?? "";
        HeaderText.Visibility = Header is null ? Visibility.Collapsed : Visibility.Visible;
        Trigger.MinHeight = Header is null ? 34 : 44;
        ValueText.Text = SelectedItem?.TriggerLabel ?? SelectedItem?.Label ?? PlaceholderText ?? "";
        Arrow.Visibility = CanOpen ? Visibility.Visible : Visibility.Collapsed;
        Trigger.IsTabStop = CanOpen && !IsLocked;
        Trigger.IsHitTestVisible = CanOpen && !IsLocked;
        Trigger.Opacity = IsLocked ? 0.45 : 1;
        var name = Header ?? AutomationProperties.GetName(this);
        AutomationProperties.SetName(Trigger, string.IsNullOrEmpty(name) ? ValueText.Text : $"{name}：{ValueText.Text}");
        if ((!CanOpen || IsLocked) && isOpen)
            Menu.Hide();
    }

    private void OnTriggerClick(object sender, RoutedEventArgs e)
    {
        if (!CanOpen || IsLocked || isOpen || XamlRoot is null)
            return;

        var bounds = Trigger.TransformToVisual(XamlRoot.Content)
            .TransformBounds(new global::Windows.Foundation.Rect(0, 0, Trigger.ActualWidth, Trigger.ActualHeight));
        var below = XamlRoot.Size.Height - bounds.Bottom;
        var above = bounds.Top;
        var chrome = 20 + (InputPlaceholder is null ? 0 : 48) + (NoteText.Visibility == Visibility.Visible ? 34 : 0);
        var separatorHeight = Items.Take(8).Count(item => item.SeparatorBefore) * 13;
        var desired = Math.Min(8, Items.Count) * RowHeight + separatorHeight + chrome;
        var placeAbove = below < desired && above > below;
        Rows.MaxHeight = Math.Clamp((placeAbove ? above : below) - chrome, RowHeight, 8 * RowHeight + separatorHeight);
        Menu.Placement = placeAbove ? FlyoutPlacementMode.TopEdgeAlignedLeft : FlyoutPlacementMode.BottomEdgeAlignedLeft;
        Menu.ShowAt(Trigger);
    }

    private void OnOpening(object sender, object e)
    {
        Opening?.Invoke(this, EventArgs.Empty);
        MenuPanel.MinWidth = Math.Max(0, Trigger.ActualWidth - 2);
        InputRow.Visibility = InputPlaceholder is null ? Visibility.Collapsed : Visibility.Visible;
        Entry.PlaceholderText = InputPlaceholder ?? "";
        Entry.Text = "";
        RenderRows();
    }

    private void OnOpened(object sender, object e)
    {
        isOpen = true;
        Trigger.Background = Palette.Brush("CgFill3Brush");
        AnimateArrow(180);
        FocusRow(SelectedIndex);
    }

    private void OnClosed(object sender, object e)
    {
        isOpen = false;
        Trigger.Background = Palette.Brush("CgFill1Brush");
        AnimateArrow(0);
    }

    private void RenderRows()
    {
        var focused = XamlRoot is null ? null : FocusManager.GetFocusedElement(XamlRoot);
        var previous = focused is Button button ? rowButtons.IndexOf(button) : -1;
        var previousItem = previous >= 0 ? rowButtons[previous].Tag as DropdownItem : null;
        rowButtons.Clear();
        Rows.Items.Clear();
        for (var index = 0; index < Items.Count; index++)
        {
            var item = Items[index];
            if (item.SeparatorBefore)
            {
                Rows.Items.Add(new Border
                {
                    Height = 1, Background = Palette.Brush("CgLineBrush"), Margin = new Thickness(4, 6, 4, 6),
                    IsHitTestVisible = false,
                });
            }
            var rowIndex = index;
            var row = CreateRow(item, index == SelectedIndex);
            row.Click += (_, _) => Select(rowIndex);
            rowButtons.Add(row);
            Rows.Items.Add(row);
        }
        if (previousItem is not null)
        {
            var matching = rowButtons.FindIndex(row => row.Tag is DropdownItem item &&
                Equals(item.Value, previousItem.Value) && item.Label == previousItem.Label);
            FocusRow(matching < 0 ? SelectedIndex : matching);
        }
    }

    internal static DropdownMark MarkFor(TrackBadgeKind kind) => kind switch
    {
        TrackBadgeKind.Done => DropdownMark.Green,
        TrackBadgeKind.Partial => DropdownMark.Amber,
        TrackBadgeKind.Running => DropdownMark.BluePulse,
        TrackBadgeKind.Queued => DropdownMark.Grey,
        _ => DropdownMark.None
    };

    internal static Button CreateRow(DropdownItem item, bool selected)
    {
        var content = new Grid { ColumnSpacing = 8 };
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        content.Children.Add(new Border
        {
            Width = 2, Height = 15, CornerRadius = new CornerRadius(1), VerticalAlignment = VerticalAlignment.Center,
            Background = selected ? Palette.Brush("CgAccentBrush") : null
        });
        var label = new TextBlock
        {
            Text = item.Label, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = Palette.Brush(selected ? "CgTextBrush" : "CgSubBrush"), VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(label, 1);
        content.Children.Add(label);
        if (!string.IsNullOrEmpty(item.Aside))
        {
            var badge = CreateBadge(item.Aside, item.Mark);
            Grid.SetColumn(badge, 2);
            content.Children.Add(badge);
        }

        var button = new Button
        {
            Style = (Style)Application.Current.Resources["CgGhostButtonStyle"],
            CornerRadius = new CornerRadius(8), Height = RowHeight, MinWidth = 0, Padding = new Thickness(6, 0, 8, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Tag = item, Content = content
        };
        AutomationProperties.SetName(button, item.Aside is null ? item.Label : $"{item.Label}，{item.Aside}");
        return button;
    }

    internal static StackPanel CreateBadge(string text, DropdownMark mark)
    {
        var badge = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        if (mark != DropdownMark.None)
        {
            var dot = new Ellipse
            {
                Width = 6, Height = 6, VerticalAlignment = VerticalAlignment.Center,
                Fill = Palette.Brush(mark switch
                {
                    DropdownMark.Green => "CgSuccessBrush",
                    DropdownMark.Amber => "CgWarningBrush",
                    DropdownMark.BluePulse => "CgAccentBrush",
                    _ => "CgFaintBrush"
                })
            };
            if (mark == DropdownMark.BluePulse && !Motion.IsReduced)
            {
                Storyboard? pulse = null;
                dot.Loaded += (_, _) =>
                {
                    pulse = Animate(dot, "Opacity", 0.35, 750, repeat: true);
                };
                dot.Unloaded += (_, _) => pulse?.Stop();
            }
            badge.Children.Add(dot);
        }
        badge.Children.Add(new TextBlock { Text = text, Foreground = Palette.Brush("CgFaintBrush"), FontSize = 11 });
        return badge;
    }

    private void FocusRow(int index)
    {
        if (rowButtons.Count == 0)
        {
            if (InputPlaceholder is not null)
                Entry.Focus(FocusState.Keyboard);
            return;
        }
        var row = Math.Clamp(index, 0, rowButtons.Count - 1);
        Rows.ScrollIntoView(rowButtons[row]);
        Rows.UpdateLayout();
        rowButtons[row].Focus(FocusState.Keyboard);
    }

    private void Select(int index)
    {
        if (IsLocked)
            return;
        Menu.Hide();
        var changed = selectedIndex != index;
        selectedIndex = index;
        UpdateTrigger();
        if (changed)
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        Trigger.Focus(FocusState.Keyboard);
    }

    private void OnMenuKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var focused = FocusManager.GetFocusedElement(XamlRoot);
        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            Menu.Hide();
            Trigger.Focus(FocusState.Keyboard);
        }
        else if (e.Key == VirtualKey.Enter && ReferenceEquals(focused, Entry))
        {
            e.Handled = true;
            SubmitText();
        }
        else if (focused is Button row && e.Key is VirtualKey.Up or VirtualKey.Down && rowButtons.IndexOf(row) is >= 0 and var index)
        {
            e.Handled = true;
            if (e.Key == VirtualKey.Down && index == rowButtons.Count - 1 && InputPlaceholder is not null)
                Entry.Focus(FocusState.Keyboard);
            else
                FocusRow(index + (e.Key == VirtualKey.Up ? -1 : 1));
        }
    }

    private void OnSubmitClick(object sender, RoutedEventArgs e) => SubmitText();

    private void SubmitText()
    {
        if (IsLocked)
            return;
        var text = Entry.Text.Trim();
        if (text.Length == 0)
            return;
        Menu.Hide();
        TextSubmitted?.Invoke(this, text);
        Trigger.Focus(FocusState.Keyboard);
    }

    private void AnimateArrow(double angle) => Animate(ArrowRotation, "Angle", angle, 150);

    private static Storyboard Animate(DependencyObject target, string property, double to, int milliseconds, bool repeat = false)
    {
        var animation = new DoubleAnimation { To = to, Duration = TimeSpan.FromMilliseconds(milliseconds), AutoReverse = repeat };
        if (repeat)
            animation.RepeatBehavior = RepeatBehavior.Forever;
        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, property);
        var storyboard = new Storyboard();
        storyboard.Children.Add(animation);
        storyboard.Begin();
        return storyboard;
    }
}
