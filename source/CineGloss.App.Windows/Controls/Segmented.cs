using CineGloss.App.Windows.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;

namespace CineGloss.App.Windows.Controls;

/// <summary>
/// Pill-shaped segmented control (UX-VIS-18) with the sliding selection (UX-VIS-20). Used for display mode,
/// panel tabs, seasons, sort order and setting options.
/// </summary>
public sealed partial class Segmented : UserControl
{
    public static readonly DependencyProperty SelectedIndexProperty = DependencyProperty.Register(
        nameof(SelectedIndex), typeof(int), typeof(Segmented), new PropertyMetadata(-1, (d, e) => ((Segmented)d).OnSelectedIndexChanged((int)e.OldValue)));

    private readonly Grid root = new();
    private readonly Canvas layer = new() { IsHitTestVisible = false };
    private readonly Grid items = new() { ColumnSpacing = 2 };
    private readonly SlidingIndicator indicator;
    private readonly Border pill;
    private readonly List<Button> buttons = [];
    private IReadOnlyList<string> labels = [];
    private double itemHeight = 30;
    private bool stretch;

    public Segmented()
    {
        pill = new Border { Background = Palette.Brush("CgFill3Brush"), CornerRadius = new CornerRadius(15) };
        layer.Children.Add(pill);
        root.Background = Palette.Brush("CgFill1Brush");
        root.CornerRadius = new CornerRadius(18);
        root.Padding = new Thickness(3);
        root.Children.Add(layer);
        root.Children.Add(items);
        indicator = new SlidingIndicator(pill, layer);
        Content = root;
        IsTabStop = false;
        HorizontalAlignment = HorizontalAlignment.Left;
    }

    public event EventHandler<int>? SelectionChanged;

    public int SelectedIndex
    {
        get => (int)GetValue(SelectedIndexProperty);
        set => SetValue(SelectedIndexProperty, value);
    }

    public IReadOnlyList<string> Items
    {
        get => labels;
        set
        {
            labels = value;
            Rebuild();
        }
    }

    /// <summary>Item height: 30 (default), 32 for the panel tabs, 26 for compact rows.</summary>
    public double ItemHeight
    {
        get => itemHeight;
        set
        {
            itemHeight = value;
            pill.CornerRadius = new CornerRadius(value / 2);
            root.CornerRadius = new CornerRadius(value / 2 + 3);
            foreach (var button in buttons)
                ApplySize(button);
        }
    }

    /// <summary>When true the items share the width equally (panel tabs).</summary>
    public bool Stretch
    {
        get => stretch;
        set
        {
            stretch = value;
            HorizontalAlignment = value ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
            Rebuild();
        }
    }

    public IReadOnlyList<Button> ItemButtons => buttons;

    public void Focus(int index)
    {
        if (index >= 0 && index < buttons.Count)
            buttons[index].Focus(FocusState.Keyboard);
    }

    private void Rebuild()
    {
        items.Children.Clear();
        items.ColumnDefinitions.Clear();
        buttons.Clear();
        for (var i = 0; i < labels.Count; i++)
        {
            items.ColumnDefinitions.Add(new ColumnDefinition { Width = stretch ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            var index = i;
            var button = new Button
            {
                Content = labels[i],
                Style = (Style)Application.Current.Resources["CgSegmentItemStyle"],
                HorizontalAlignment = stretch ? HorizontalAlignment.Stretch : HorizontalAlignment.Left,
            };
            ApplySize(button);
            AutomationProperties.SetName(button, labels[i]);
            button.Click += (_, _) => Select(index);
            Grid.SetColumn(button, i);
            items.Children.Add(button);
            buttons.Add(button);
        }
        UpdateItems(animate: false);
    }

    private void ApplySize(Button button)
    {
        button.Height = itemHeight;
        button.CornerRadius = new CornerRadius(itemHeight / 2);
        button.FontSize = itemHeight >= 32 ? 14 : itemHeight <= 26 ? 12 : 13;
        button.Padding = new Thickness(itemHeight <= 26 ? 9 : 13, 0, itemHeight <= 26 ? 9 : 13, 0);
    }

    private void Select(int index)
    {
        if (index == SelectedIndex)
            return;
        SelectedIndex = index;
        SelectionChanged?.Invoke(this, index);
    }

    private void OnSelectedIndexChanged(int previous)
    {
        UpdateItems(animate: previous >= 0);
    }

    private void UpdateItems(bool animate)
    {
        for (var i = 0; i < buttons.Count; i++)
            buttons[i].Foreground = Palette.Brush(i == SelectedIndex ? "CgTextBrush" : "CgSubBrush");
        indicator.MoveTo(SelectedIndex >= 0 && SelectedIndex < buttons.Count ? buttons[SelectedIndex] : null, animate);
    }
}
