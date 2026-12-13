using CineGloss.App.Windows.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace CineGloss.App.Windows.Controls;

/// <summary>
/// One row of a settings list (UX-SET layout): the name with an optional faint hint on the left, the control on the
/// right. Rows after the first in their panel draw a hairline above them.
/// </summary>
[ContentProperty(Name = nameof(Control))]
public sealed partial class SettingsRow : UserControl
{
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(SettingsRow), new PropertyMetadata(string.Empty, (d, e) => ((SettingsRow)d).UpdateLabel((string)e.NewValue)));

    public static readonly DependencyProperty HintProperty = DependencyProperty.Register(
        nameof(Hint), typeof(string), typeof(SettingsRow), new PropertyMetadata(null, (d, _) => ((SettingsRow)d).UpdateHint()));

    public static readonly DependencyProperty HintIsErrorProperty = DependencyProperty.Register(
        nameof(HintIsError), typeof(bool), typeof(SettingsRow), new PropertyMetadata(false, (d, _) => ((SettingsRow)d).UpdateHint()));

    public static readonly DependencyProperty ControlProperty = DependencyProperty.Register(
        nameof(Control), typeof(UIElement), typeof(SettingsRow), new PropertyMetadata(null, (d, e) => ((SettingsRow)d).host.Content = e.NewValue));

    private readonly Grid root = new() { ColumnSpacing = 14, MinHeight = 54, Padding = new Thickness(18, 10, 18, 10) };
    private readonly TextBlock label = new()
    {
        FontSize = 14, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
        Visibility = Visibility.Collapsed
    };
    private readonly TextBlock hint = new() { Margin = new Thickness(0, 3, 0, 0), Visibility = Visibility.Collapsed };
    private readonly ContentPresenter host = new() { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
    internal ContentPresenter Details { get; } = new();

    public SettingsRow()
    {
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        hint.Style = (Style)Application.Current.Resources["CgHintTextStyle"];
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(label);
        text.Children.Add(hint);
        text.Children.Add(Details);
        root.Children.Add(text);
        Grid.SetColumn(host, 1);
        root.Children.Add(host);
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.BorderBrush = Palette.Brush("CgLineBrush");
        root.SizeChanged += (_, e) => UpdateStacking(e.NewSize.Width);
        host.SizeChanged += (_, _) => UpdateStacking(root.ActualWidth);
        Content = root;
        IsTabStop = false;
        Loaded += (_, _) => UpdateLine();
    }

    /// <summary>The label column keeps at least this much room; below it the control drops under the label.</summary>
    private const double MinLabelWidth = 180;
    private bool stacked;
    private double controlWidth;

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string? Hint
    {
        get => (string?)GetValue(HintProperty);
        set => SetValue(HintProperty, value);
    }

    /// <summary>Draws the hint in the danger color (an invalid address).</summary>
    public bool HintIsError
    {
        get => (bool)GetValue(HintIsErrorProperty);
        set => SetValue(HintIsErrorProperty, value);
    }

    public UIElement? Control
    {
        get => (UIElement?)GetValue(ControlProperty);
        set => SetValue(ControlProperty, value);
    }

    private void UpdateHint()
    {
        hint.Text = Hint ?? string.Empty;
        hint.Visibility = string.IsNullOrEmpty(Hint) ? Visibility.Collapsed : Visibility.Visible;
        hint.Foreground = Palette.Brush(HintIsError ? "CgDangerTextBrush" : "CgFaintBrush");
    }

    private void UpdateLabel(string text)
    {
        label.Text = text;
        label.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>
    /// In narrow windows a wide control (a segmented switch, a text box) would squeeze the name into a sliver, so the
    /// row stacks: name and hint on top, the control left-aligned underneath.
    /// </summary>
    private void UpdateStacking(double width)
    {
        if (width <= 0 || host.Content is null)
            return;
        if (!stacked)
            controlWidth = host.DesiredSize.Width;
        var room = width - root.Padding.Left - root.Padding.Right - root.ColumnSpacing - controlWidth;
        var stack = room < MinLabelWidth + (stacked ? 20 : 0);
        if (stack == stacked)
            return;
        stacked = stack;
        Grid.SetRow(host, stack ? 1 : 0);
        Grid.SetColumn(host, stack ? 0 : 1);
        host.HorizontalAlignment = stack ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        host.Margin = new Thickness(0, stack ? 10 : 0, 0, 0);
    }

    private void UpdateLine()
    {
        var first = Parent is Panel panel && panel.Children.FirstOrDefault(c => c.Visibility == Visibility.Visible) == this;
        root.BorderThickness = new Thickness(0, first ? 0 : 1, 0, 0);
    }
}
