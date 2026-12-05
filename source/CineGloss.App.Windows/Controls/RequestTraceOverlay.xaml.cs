using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using CineGloss.App.Windows.Themes;
using CineGloss.Core.Translation;
using CineGloss.Presentation.Player.Translation.Trace;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI;
using Windows.UI.Text;

namespace CineGloss.App.Windows.Controls;

public sealed partial class RequestTraceOverlay : UserControl
{
    private static readonly SolidColorBrush TransparentBrush = new(Colors.Transparent);
    private static readonly FontFamily MonoFont = (FontFamily)Application.Current.Resources["CgMonoFontFamily"];

    private RequestTraceViewModel? viewModel;
    private CancellationTokenSource? loadCts;
    private CancellationTokenSource? toastCts;
    private bool syncingSwitches;
    private bool spoilerRevealed;
    private bool isNarrow;

    public RequestTraceOverlay()
    {
        InitializeComponent();

        var factory = new CodeLineElementFactory();
        RequestRepeater.ItemTemplate = factory;
        ResponseRepeater.ItemTemplate = factory;

        CueFilterSwitch.SelectionChanged += OnCueFilterChanged;
        RequestModeSwitch.Items = ["user 展开", "原样"];
        RequestModeSwitch.SelectedIndex = 0;
        RequestModeSwitch.SelectionChanged += OnRequestModeChanged;

        ResponseModeSwitch.Items = ["合并后的 JSON", "原始流"];
        ResponseModeSwitch.SelectedIndex = 0;
        ResponseModeSwitch.SelectionChanged += OnResponseModeChanged;
    }

    public bool IsOpen => Visibility == Visibility.Visible;

    public DependencyObject FocusScope => OverlayRoot;

    public event EventHandler? Closed;

    public void FocusInitial() => CloseButton.Focus(FocusState.Programmatic);

    public async Task OpenAsync(RequestTraceViewModel vm, TraceTarget target, UIElement returnFocus)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ArgumentNullException.ThrowIfNull(target);
        _ = returnFocus;

        DetachViewModel();
        CancelPendingLoad();

        viewModel = vm;
        vm.PropertyChanged += OnViewModelChanged;
        spoilerRevealed = false;
        CopyToast.Visibility = Visibility.Collapsed;

        Visibility = Visibility.Visible;
        PlayOpenAnimation();
        FocusInitial();

        var cts = new CancellationTokenSource();
        loadCts = cts;
        try
        {
            await vm.LoadAsync(target, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (cts.IsCancellationRequested || !ReferenceEquals(viewModel, vm))
            return;

        RenderAll();
    }

    public void Close()
    {
        if (!IsOpen)
            return;

        CancelPendingLoad();
        CancelToast();
        DetachViewModel();
        RequestRepeater.ItemsSource = null;
        ResponseRepeater.ItemsSource = null;
        Visibility = Visibility.Collapsed;
        Closed?.Invoke(this, EventArgs.Empty);
    }

    private void DetachViewModel()
    {
        if (viewModel is not null)
        {
            viewModel.PropertyChanged -= OnViewModelChanged;
            viewModel = null;
        }
    }

    private void CancelPendingLoad()
    {
        loadCts?.Cancel();
        loadCts?.Dispose();
        loadCts = null;
    }

    private void CancelToast()
    {
        toastCts?.Cancel();
        toastCts?.Dispose();
        toastCts = null;
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (viewModel is null || !IsOpen)
            return;

        switch (e.PropertyName)
        {
            case nameof(RequestTraceViewModel.Tab):
            case nameof(RequestTraceViewModel.TabHint):
                RenderTabs();
                UpdateActiveTabVisibility(animate: true);
                break;
            case nameof(RequestTraceViewModel.SelectedAttempt):
                spoilerRevealed = false;
                RenderAll();
                break;
            case nameof(RequestTraceViewModel.OpenPart):
                RenderRequestParts();
                RenderOpenPartBody();
                break;
            case nameof(RequestTraceViewModel.BeforeOpen):
            case nameof(RequestTraceViewModel.AfterOpen):
            case nameof(RequestTraceViewModel.VisibleRows):
            case nameof(RequestTraceViewModel.HiddenCount):
            case nameof(RequestTraceViewModel.Filter):
                RenderCueTable();
                break;
            case nameof(RequestTraceViewModel.RequestLines):
            case nameof(RequestTraceViewModel.RequestSize):
            case nameof(RequestTraceViewModel.ExpandUser):
                RenderRawRequest();
                break;
            case nameof(RequestTraceViewModel.ResponseLines):
            case nameof(RequestTraceViewModel.ResponseLabel):
            case nameof(RequestTraceViewModel.ShowStream):
                RenderRawResponse();
                break;
        }
    }

    private void RenderAll()
    {
        if (viewModel is not { } vm)
            return;

        var hasError = !string.IsNullOrEmpty(vm.LoadError);
        ErrorPanel.Visibility = hasError ? Visibility.Visible : Visibility.Collapsed;
        ErrorText.Text = vm.LoadError ?? "";

        StatsGrid.Visibility = hasError ? Visibility.Collapsed : Visibility.Visible;
        TabsBar.Visibility = hasError ? Visibility.Collapsed : Visibility.Visible;

        if (hasError)
        {
            HeaderTitleText.Text = "请求与回复";
            StatusChipBorder.Visibility = Visibility.Collapsed;
            HeaderLineText.Text = "";
            AttemptBarBorder.Visibility = Visibility.Collapsed;
            AttemptBarNarrowHost.Visibility = Visibility.Collapsed;
            ProcessScroll.Visibility = Visibility.Collapsed;
            CompareScroll.Visibility = Visibility.Collapsed;
            RawGrid.Visibility = Visibility.Collapsed;
            FilePathChip.Visibility = Visibility.Collapsed;
            OpenFolderButton.Visibility = Visibility.Collapsed;
            return;
        }

        RenderHeader();
        RenderStats();
        RenderTabs();
        RenderProcessTab();
        RenderCompareTab();
        RenderRawRequest();
        RenderRawResponse();
        RenderFooter();
        UpdateActiveTabVisibility(animate: false);
    }

    private void RenderHeader()
    {
        if (viewModel is not { } vm)
            return;

        HeaderTitleText.Text = vm.HeaderTitle;
        HeaderLineText.Text = vm.HeaderLine;

        StatusChipBorder.Visibility = string.IsNullOrEmpty(vm.StatusText) ? Visibility.Collapsed : Visibility.Visible;
        StatusChipText.Text = vm.StatusText;
        var (fg, bg) = StateBrushes(vm.StatusStyle);
        StatusChipText.Foreground = fg;
        StatusChipBorder.Background = bg;

        AttemptBarHost.Children.Clear();
        for (var i = 0; i < vm.Attempts.Count; i++)
        {
            var idx = i;
            var item = vm.Attempts[i];
            var selected = idx == vm.SelectedAttempt;

            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
            row.Children.Add(new Ellipse
            {
                Width = 7,
                Height = 7,
                VerticalAlignment = VerticalAlignment.Center,
                Fill = DotBrush(item.DotStyle)
            });
            row.Children.Add(new TextBlock
            {
                Text = item.Label,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = selected ? Palette.Brush("CgOnAccentBrush") : Palette.Brush("CgSubBrush"),
                VerticalAlignment = VerticalAlignment.Center
            });
            if (!string.IsNullOrEmpty(item.Summary))
            {
                row.Children.Add(new TextBlock
                {
                    Text = item.Summary,
                    FontSize = 12,
                    FontWeight = FontWeights.Normal,
                    Foreground = Palette.Brush("CgFaintBrush"),
                    VerticalAlignment = VerticalAlignment.Center
                });
            }

            var btn = new Button
            {
                Style = (Style)Application.Current.Resources["CgButtonStyle"],
                Height = 30,
                Padding = new Thickness(14, 0, 14, 0),
                CornerRadius = new CornerRadius(15),
                Background = selected ? Palette.Brush("CgFill3Brush") : TransparentBrush,
                Content = row
            };
            btn.Click += (_, _) =>
            {
                if (viewModel is not null)
                    viewModel.SelectedAttempt = idx;
            };
            AttemptBarHost.Children.Add(btn);
        }

        UpdateAttemptBarPlacement();
    }

    private void RenderStats()
    {
        if (viewModel is not { } vm)
            return;

        StatsGrid.Children.Clear();
        StatsGrid.ColumnDefinitions.Clear();
        StatsGrid.RowDefinitions.Clear();

        var cols = isNarrow ? 3 : 6;
        var rows = (int)Math.Ceiling(vm.Stats.Count / (double)cols);
        for (var c = 0; c < cols; c++)
            StatsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var r = 0; r < rows; r++)
            StatsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        for (var i = 0; i < vm.Stats.Count; i++)
        {
            var stat = vm.Stats[i];
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = stat.Label,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = Palette.Brush("CgFaintBrush"),
                Margin = new Thickness(0, 0, 0, 4)
            });
            var valueText = new TextBlock
            {
                Text = stat.Value,
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = Palette.Brush("CgTextBrush"),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Typography.SetNumeralAlignment(valueText, FontNumeralAlignment.Tabular);
            stack.Children.Add(valueText);
            stack.Children.Add(new TextBlock
            {
                Text = stat.Note,
                FontSize = 11,
                Foreground = Palette.Brush("CgFaintBrush"),
                Margin = new Thickness(0, 2, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            var tile = new Border
            {
                Background = Palette.Brush("CgFill1Brush"),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(14, 12, 14, 12),
                Child = stack
            };
            Grid.SetRow(tile, i / cols);
            Grid.SetColumn(tile, i % cols);
            StatsGrid.Children.Add(tile);
        }
    }

    private void RenderTabs()
    {
        if (viewModel is not { } vm)
            return;

        TabHintText.Text = vm.TabHint;
        TabButtonsHost.Children.Clear();

        (TraceTab Tab, string Icon, string Label)[] tabs =
        [
            (TraceTab.Process, "list", "过程"),
            (TraceTab.Compare, "cols", vm.CompareTabLabel),
            (TraceTab.Raw, "code", "原始数据")
        ];

        foreach (var (tab, icon, label) in tabs)
        {
            var selected = vm.Tab == tab;
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
            content.Children.Add(new IconView
            {
                Kind = icon,
                Size = 15,
                Foreground = selected ? Palette.Brush("CgOnAccentBrush") : Palette.Brush("CgSubBrush")
            });
            content.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = selected ? Palette.Brush("CgOnAccentBrush") : Palette.Brush("CgSubBrush"),
                VerticalAlignment = VerticalAlignment.Center
            });

            var btn = new Button
            {
                Style = (Style)Application.Current.Resources["CgButtonStyle"],
                Height = 30,
                Padding = new Thickness(14, 0, 14, 0),
                CornerRadius = new CornerRadius(15),
                Background = selected ? Palette.Brush("CgFill3Brush") : TransparentBrush,
                Content = content
            };
            var targetTab = tab;
            btn.Click += (_, _) =>
            {
                if (viewModel is not null)
                    viewModel.Tab = targetTab;
            };
            TabButtonsHost.Children.Add(btn);
        }
    }

    private void UpdateActiveTabVisibility(bool animate)
    {
        if (viewModel is not { } vm || !string.IsNullOrEmpty(vm.LoadError))
            return;

        ProcessScroll.Visibility = vm.Tab == TraceTab.Process ? Visibility.Visible : Visibility.Collapsed;
        CompareScroll.Visibility = vm.Tab == TraceTab.Compare ? Visibility.Visible : Visibility.Collapsed;
        RawGrid.Visibility = vm.Tab == TraceTab.Raw ? Visibility.Visible : Visibility.Collapsed;

        if (!animate || Motion.IsReduced)
            return;

        UIElement active = vm.Tab switch
        {
            TraceTab.Process => ProcessScroll,
            TraceTab.Compare => CompareScroll,
            _ => RawGrid
        };
        var anim = new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = TimeSpan.FromMilliseconds(200),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        var sb = new Storyboard();
        Storyboard.SetTarget(anim, active);
        Storyboard.SetTargetProperty(anim, "Opacity");
        sb.Children.Add(anim);
        sb.Begin();
    }

    private void RenderProcessTab()
    {
        if (viewModel is not { } vm)
            return;

        TimelineHost.Children.Clear();
        for (var i = 0; i < vm.Steps.Count; i++)
        {
            var step = vm.Steps[i];
            var isLast = i == vm.Steps.Count - 1;
            TimelineHost.Children.Add(BuildStepElement(step, isLast, vm.Arrivals));
        }

        // Composition card
        CompositionTotalText.Text = vm.CompositionTotal;
        CompositionNoteText.Text = vm.CompositionNote;
        CompositionBandHost.Children.Clear();
        CompositionBandHost.ColumnDefinitions.Clear();
        CompositionLegendHost.Children.Clear();

        for (var i = 0; i < vm.Composition.Count; i++)
        {
            var slice = vm.Composition[i];
            var brush = SliceBrush(slice.ColorIndex);
            CompositionBandHost.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(Math.Max(1, slice.Tokens), GridUnitType.Star)
            });

            var seg = new Border
            {
                Background = brush,
                CornerRadius = new CornerRadius(i == 0 ? 7 : 0, i == vm.Composition.Count - 1 ? 7 : 0, i == vm.Composition.Count - 1 ? 7 : 0, i == 0 ? 7 : 0)
            };
            ToolTipService.SetToolTip(seg, $"{slice.Name} · {slice.Tokens:N0} tokens");
            Grid.SetColumn(seg, i);
            CompositionBandHost.Children.Add(seg);

            var legendGrid = new Grid { ColumnSpacing = 10 };
            legendGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            legendGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            legendGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var swatch = new Border
            {
                Width = 10,
                Height = 10,
                CornerRadius = new CornerRadius(3),
                Background = brush,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(swatch, 0);
            legendGrid.Children.Add(swatch);

            var textStack = new StackPanel();
            textStack.Children.Add(new TextBlock
            {
                Text = slice.Name,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = Palette.Brush("CgTextBrush")
            });
            if (!string.IsNullOrEmpty(slice.Note))
            {
                textStack.Children.Add(new TextBlock
                {
                    Text = slice.Note,
                    FontSize = 11.5,
                    Foreground = Palette.Brush("CgFaintBrush")
                });
            }
            Grid.SetColumn(textStack, 1);
            legendGrid.Children.Add(textStack);

            var tokText = new TextBlock
            {
                Text = string.Create(CultureInfo.InvariantCulture, $"{slice.Tokens:N0}"),
                FontFamily = MonoFont,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = Palette.Brush("CgSubBrush"),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(tokText, 2);
            legendGrid.Children.Add(tokText);

            var key = slice.Key;
            var legendBtn = new Button
            {
                Style = (Style)Application.Current.Resources["CgButtonStyle"],
                Background = key == TracePartKey.Reference ? Palette.Brush("CgRefTintBrush") : TransparentBrush,
                Height = double.NaN,
                Padding = key == TracePartKey.Reference ? new Thickness(8, 6, 8, 6) : new Thickness(8, 7, 8, 7),
                CornerRadius = new CornerRadius(10),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Content = legendGrid
            };
            legendBtn.Click += (_, _) => viewModel?.SelectPart(key);
            CompositionLegendHost.Children.Add(legendBtn);
        }

        // Usage card
        UsageCard.Visibility = vm.Usage.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        UsageNoteText.Text = vm.UsageNote;
        UsageGrid.Children.Clear();
        UsageGrid.ColumnDefinitions.Clear();
        UsageGrid.RowDefinitions.Clear();

        UsageGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        UsageGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        UsageGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        UsageGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        AddUsageHeader("", 0);
        AddUsageHeader("发请求前估算", 1);
        AddUsageHeader("服务返回", 2);

        for (var i = 0; i < vm.Usage.Count; i++)
        {
            var row = vm.Usage[i];
            var r = i + 1;
            UsageGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var lbl = new TextBlock
            {
                Text = row.Label,
                FontSize = 13,
                Foreground = Palette.Brush("CgSubBrush"),
                VerticalAlignment = VerticalAlignment.Top
            };
            Grid.SetRow(lbl, r);
            Grid.SetColumn(lbl, 0);
            UsageGrid.Children.Add(lbl);

            var estBlock = new TextBlock
            {
                FontFamily = MonoFont,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = Palette.Brush("CgTextBrush"),
                TextWrapping = TextWrapping.Wrap
            };
            estBlock.Inlines.Add(new Run { Text = row.Estimate });
            if (!string.IsNullOrEmpty(row.EstimateSuffix))
            {
                estBlock.Inlines.Add(new Run
                {
                    Text = row.EstimateSuffix,
                    FontWeight = FontWeights.Normal,
                    Foreground = Palette.Brush("CgFaintBrush")
                });
            }
            Grid.SetRow(estBlock, r);
            Grid.SetColumn(estBlock, 1);
            UsageGrid.Children.Add(estBlock);

            var actStack = new StackPanel { Spacing = 5 };
            actStack.Children.Add(new TextBlock
            {
                Text = row.Actual,
                FontFamily = MonoFont,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = Palette.Brush("CgTextBrush")
            });
            if (row.Meter is { } ratio)
            {
                var track = new Grid
                {
                    Height = 5,
                    CornerRadius = new CornerRadius(3),
                    Background = Palette.Brush("CgFill2Brush")
                };
                var clamped = Math.Clamp(ratio, 0, 1);
                track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(clamped, GridUnitType.Star) });
                track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.0001, 1 - clamped), GridUnitType.Star) });
                var fill = new Border
                {
                    CornerRadius = new CornerRadius(3),
                    Background = row.MeterStyle == "ok" ? Palette.Brush("CgSuccessBrush") : Palette.Brush("CgAccentBrush")
                };
                Grid.SetColumn(fill, 0);
                track.Children.Add(fill);
                actStack.Children.Add(track);
            }
            Grid.SetRow(actStack, r);
            Grid.SetColumn(actStack, 2);
            UsageGrid.Children.Add(actStack);
        }
    }

    private void AddUsageHeader(string text, int col)
    {
        var tb = new TextBlock
        {
            Text = text,
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = Palette.Brush("CgFaintBrush")
        };
        Grid.SetRow(tb, 0);
        Grid.SetColumn(tb, col);
        UsageGrid.Children.Add(tb);
    }

    private UIElement BuildStepElement(TraceStep step, bool isLast, ArrivalChart? arrivals)
    {
        var grid = new Grid { ColumnSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var markerColumn = new Grid();
        markerColumn.RowDefinitions.Add(new RowDefinition { Height = new GridLength(22) });
        markerColumn.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var (fg, bg) = StateBrushes(step.Style);
        var circle = new Border
        {
            Width = 22,
            Height = 22,
            CornerRadius = new CornerRadius(11),
            Background = bg,
            Child = new IconView
            {
                Kind = step.Style == "ok" ? "check" : "alert",
                Size = 13,
                Foreground = fg,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        Grid.SetRow(circle, 0);
        markerColumn.Children.Add(circle);

        if (!isLast)
        {
            var line = new Border
            {
                Width = 2,
                Background = Palette.Brush("CgLineBrush"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 0)
            };
            Grid.SetRow(line, 1);
            markerColumn.Children.Add(line);
        }

        Grid.SetColumn(markerColumn, 0);
        grid.Children.Add(markerColumn);

        var body = new StackPanel { Margin = new Thickness(0, 0, 0, isLast ? 0 : 18) };
        var head = new Grid();
        head.Children.Add(new TextBlock
        {
            Text = step.Title,
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = Palette.Brush("CgTextBrush")
        });
        head.Children.Add(new TextBlock
        {
            Text = step.Time,
            FontFamily = MonoFont,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = Palette.Brush("CgFaintBrush"),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        });
        body.Children.Add(head);

        var desc = new TextBlock
        {
            Margin = new Thickness(0, 4, 0, 0),
            FontSize = 13,
            LineHeight = 21,
            Foreground = Palette.Brush("CgSubBrush"),
            TextWrapping = TextWrapping.Wrap
        };
        AppendFormattedInlines(desc.Inlines, step.Text);
        body.Children.Add(desc);

        if (step.Details is { Count: > 0 })
        {
            foreach (var detail in step.Details)
                body.Children.Add(BuildStepDetailFold(detail));
        }

        if (step.ShowArrivals && arrivals is { Buckets.Count: > 0 })
            body.Children.Add(BuildArrivalChart(arrivals));

        Grid.SetColumn(body, 1);
        grid.Children.Add(body);
        return grid;
    }

    private static UIElement BuildStepDetailFold(TraceStepDetail detail)
    {
        var container = new StackPanel { Margin = new Thickness(0, 6, 0, 0), Spacing = 4 };
        var chevron = new IconView
        {
            Kind = "chevR",
            Size = 13,
            Foreground = Palette.Brush("CgFaintBrush")
        };
        var label = new TextBlock
        {
            Text = detail.Summary,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = Palette.Brush("CgFaintBrush"),
            VerticalAlignment = VerticalAlignment.Center
        };
        var toggleContent = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        toggleContent.Children.Add(chevron);
        toggleContent.Children.Add(label);

        var toggle = new Button
        {
            Style = (Style)Application.Current.Resources["CgButtonStyle"],
            Background = Palette.Brush("CgFill1Brush"),
            Height = double.NaN,
            Padding = new Thickness(10, 6, 12, 6),
            CornerRadius = new CornerRadius(10),
            HorizontalAlignment = HorizontalAlignment.Left,
            Content = toggleContent
        };

        var listStack = new StackPanel { Spacing = 3 };
        foreach (var item in detail.Items)
        {
            listStack.Children.Add(new TextBlock
            {
                Text = item,
                FontSize = 12,
                LineHeight = 19,
                Foreground = Palette.Brush("CgSubBrush"),
                TextWrapping = TextWrapping.Wrap
            });
        }

        var listBox = new Border
        {
            Visibility = Visibility.Collapsed,
            CornerRadius = new CornerRadius(10),
            Background = Palette.Brush("CgFill1Brush"),
            BorderBrush = Palette.Brush("CgLineBrush"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 8, 12, 8),
            Child = new ScrollViewer
            {
                MaxHeight = 220,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = listStack
            }
        };

        var expanded = false;
        toggle.Click += (_, _) =>
        {
            expanded = !expanded;
            chevron.Kind = expanded ? "chevD" : "chevR";
            listBox.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        };

        container.Children.Add(toggle);
        container.Children.Add(listBox);
        return container;
    }

    private static UIElement BuildArrivalChart(ArrivalChart chart)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
        var max = Math.Max(1, chart.Buckets.Max());
        var barsBorder = new Border
        {
            BorderBrush = Palette.Brush("CgLineBrush"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Height = 34
        };
        var barsGrid = new Grid { ColumnSpacing = 2 };
        var accent = Palette.Brush("CgAccentBrush");
        for (var i = 0; i < chart.Buckets.Count; i++)
        {
            barsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var val = chart.Buckets[i];
            if (val <= 0)
                continue;
            var h = Math.Max(3, 32.0 * val / max);
            var bar = new Border
            {
                MinWidth = 2,
                Height = h,
                VerticalAlignment = VerticalAlignment.Bottom,
                CornerRadius = new CornerRadius(2, 2, 0, 0),
                Background = accent,
                Opacity = 0.75
            };
            Grid.SetColumn(bar, i);
            barsGrid.Children.Add(bar);
        }
        barsBorder.Child = barsGrid;
        panel.Children.Add(barsBorder);

        var labels = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        labels.Children.Add(new TextBlock
        {
            Text = chart.StartLabel,
            FontFamily = MonoFont,
            FontSize = 11,
            Foreground = Palette.Brush("CgFaintBrush"),
            HorizontalAlignment = HorizontalAlignment.Left
        });
        labels.Children.Add(new TextBlock
        {
            Text = chart.MiddleLabel,
            FontFamily = MonoFont,
            FontSize = 11,
            Foreground = Palette.Brush("CgFaintBrush"),
            HorizontalAlignment = HorizontalAlignment.Center
        });
        labels.Children.Add(new TextBlock
        {
            Text = chart.EndLabel,
            FontFamily = MonoFont,
            FontSize = 11,
            Foreground = Palette.Brush("CgFaintBrush"),
            HorizontalAlignment = HorizontalAlignment.Right
        });
        panel.Children.Add(labels);
        return panel;
    }

    private void RenderCompareTab()
    {
        if (viewModel is not { } vm)
            return;

        if (vm.IsSeries)
        {
            BatchCompareView.Visibility = Visibility.Collapsed;
            SeriesResultViewHost.Visibility = Visibility.Visible;
            RenderSeriesResult(vm.SeriesResult);
            return;
        }

        BatchCompareView.Visibility = Visibility.Visible;
        SeriesResultViewHost.Visibility = Visibility.Collapsed;

        RenderRequestParts();
        RenderOpenPartBody();

        syncingSwitches = true;
        try
        {
            CueFilterSwitch.Items = vm.HasReference
                ? ["全部", vm.AttentionLabel, "有本句释义", vm.OfficialLabel, vm.OwnLabel, vm.UnmarkedLabel]
                : ["全部", vm.AttentionLabel, "有本句释义"];
            CueFilterSwitch.SelectedIndex = vm.Filter switch
            {
                CueFilter.Attention => 1,
                CueFilter.Glosses => 2,
                CueFilter.Official => 3,
                CueFilter.Own => 4,
                CueFilter.Unmarked => 5,
                _ => 0
            };
        }
        finally
        {
            syncingSwitches = false;
        }

        ReferenceTableNote.Text = RequestTraceViewModel.ReferenceTableNote;
        ReferenceTableNote.Visibility = vm.HasReference ? Visibility.Visible : Visibility.Collapsed;
        RenderCueTable();
    }

    private void RenderRequestParts()
    {
        if (viewModel is not { } vm)
            return;

        RequestPartsGrid.Children.Clear();
        RequestPartsGrid.ColumnDefinitions.Clear();
        RequestPartsGrid.RowDefinitions.Clear();

        var cols = isNarrow ? 2 : 4;
        var rows = (int)Math.Ceiling(vm.RequestParts.Count / (double)cols);
        for (var c = 0; c < cols; c++)
            RequestPartsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var r = 0; r < rows; r++)
            RequestPartsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        for (var i = 0; i < vm.RequestParts.Count; i++)
        {
            var part = vm.RequestParts[i];
            var isOpen = vm.OpenPart == part.Key;

            var content = new StackPanel { Spacing = 3 };
            content.Children.Add(new TextBlock
            {
                Text = part.Title,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = part.Enabled ? Palette.Brush("CgTextBrush") : Palette.Brush("CgFaintBrush")
            });
            content.Children.Add(new TextBlock
            {
                Text = part.Note,
                FontSize = 12,
                Foreground = Palette.Brush("CgFaintBrush"),
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            var key = part.Key;
            var btn = new Button
            {
                Style = (Style)Application.Current.Resources["CgButtonStyle"],
                IsEnabled = part.Enabled,
                Height = double.NaN,
                Padding = new Thickness(14, 12, 14, 12),
                CornerRadius = new CornerRadius(14),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Background = isOpen ? Palette.Brush("CgFill2Brush") : Palette.Brush("CgFill1Brush"),
                BorderBrush = isOpen ? Palette.Brush("CgAccentBrush") : TransparentBrush,
                BorderThickness = isOpen ? new Thickness(1.5) : new Thickness(0),
                Content = content
            };
            btn.Click += (_, _) =>
            {
                if (viewModel is not null)
                    viewModel.OpenPart = viewModel.OpenPart == key ? null : key;
            };
            Grid.SetRow(btn, i / cols);
            Grid.SetColumn(btn, i % cols);
            RequestPartsGrid.Children.Add(btn);
            if (key == TracePartKey.Reference)
            {
                // CgButtonStyle's template does not draw the button's border.
                var outline = new Border
                {
                    BorderBrush = Palette.Brush("CgRefBrush"),
                    BorderThickness = new Thickness(1.5),
                    CornerRadius = btn.CornerRadius,
                    IsHitTestVisible = false
                };
                Grid.SetRow(outline, Grid.GetRow(btn));
                Grid.SetColumn(outline, Grid.GetColumn(btn));
                RequestPartsGrid.Children.Add(outline);
            }
        }
    }

    private void RenderOpenPartBody()
    {
        if (viewModel is not { OpenPart: { } key } vm)
        {
            PartBodyBorder.Visibility = Visibility.Collapsed;
            PartBodyHost.Content = null;
            return;
        }

        PartBodyBorder.Visibility = Visibility.Visible;
        switch (key)
        {
            case TracePartKey.System:
                PartBodyHost.Content = new TextBlock
                {
                    Text = vm.SystemPrompt,
                    FontFamily = MonoFont,
                    FontSize = 12,
                    LineHeight = 20,
                    Foreground = Palette.Brush("CgSubBrush"),
                    TextWrapping = TextWrapping.Wrap,
                    IsTextSelectionEnabled = true
                };
                break;

            case TracePartKey.Background:
                PartBodyHost.Content = BuildSpoilerPanel(
                    vm.Background,
                    "由“剧集背景”请求生成，整部剧共用；可能含剧情，点击才显示。");
                break;

            case TracePartKey.Glossary:
                PartBodyHost.Content = BuildGlossaryPanel(vm.Glossary, "模型遇到这些原文时使用对照的译名。");
                break;

            case TracePartKey.Reference:
                var reference = new StackPanel { Spacing = 4 };
                foreach (var (rid, text) in vm.ReferenceLines)
                    reference.Children.Add(BuildReferenceLine(rid, text));
                reference.Children.Add(new TextBlock
                {
                    Text = RequestTraceViewModel.ReferencePartNote, FontSize = 12, TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 6, 0, 0), Foreground = Palette.Brush("CgFaintBrush"),
                });
                PartBodyHost.Content = reference;
                break;

            case TracePartKey.Json:
                var grid = new Grid { ColumnSpacing = 18, RowSpacing = 6 };
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                for (var i = 0; i < vm.Params.Count; i++)
                {
                    grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    var k = new TextBlock
                    {
                        Text = vm.Params[i].Name,
                        FontSize = 13,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = Palette.Brush("CgFaintBrush")
                    };
                    var v = new TextBlock
                    {
                        Text = vm.Params[i].Value,
                        FontFamily = MonoFont,
                        FontSize = 12,
                        Foreground = Palette.Brush("CgTextBrush"),
                        TextWrapping = TextWrapping.Wrap
                    };
                    Grid.SetRow(k, i);
                    Grid.SetColumn(k, 0);
                    Grid.SetRow(v, i);
                    Grid.SetColumn(v, 1);
                    grid.Children.Add(k);
                    grid.Children.Add(v);
                }
                PartBodyHost.Content = grid;
                break;

            default:
                PartBodyBorder.Visibility = Visibility.Collapsed;
                PartBodyHost.Content = null;
                break;
        }
    }

    private UIElement BuildSpoilerPanel(string? background, string note)
    {
        var stack = new StackPanel { Spacing = 8 };
        var textBlock = new TextBlock
        {
            FontSize = 13,
            LineHeight = 22,
            TextWrapping = TextWrapping.Wrap
        };

        void Sync()
        {
            if (string.IsNullOrEmpty(background))
            {
                textBlock.Text = "暂无剧情背景";
                textBlock.Foreground = Palette.Brush("CgFaintBrush");
            }
            else if (spoilerRevealed)
            {
                textBlock.Text = background;
                textBlock.Foreground = Palette.Brush("CgSubBrush");
            }
            else
            {
                textBlock.Text = "剧情背景（可能剧透，点击显示）";
                textBlock.Foreground = Palette.Brush("CgFaintBrush");
            }
        }

        Sync();
        var btn = new Button
        {
            Style = (Style)Application.Current.Resources["CgButtonStyle"],
            Background = TransparentBrush,
            Height = double.NaN,
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Content = textBlock
        };
        btn.Click += (_, _) =>
        {
            if (string.IsNullOrEmpty(background))
                return;
            spoilerRevealed = !spoilerRevealed;
            Sync();
        };
        stack.Children.Add(btn);
        stack.Children.Add(new TextBlock
        {
            Text = note,
            FontSize = 12,
            Foreground = Palette.Brush("CgFaintBrush"),
            TextWrapping = TextWrapping.Wrap
        });
        return stack;
    }

    private static UIElement BuildGlossaryPanel(IReadOnlyList<GlossaryEntry> entries, string? note)
    {
        var stack = new StackPanel { Spacing = 10 };
        if (entries.Count == 0)
        {
            stack.Children.Add(new TextBlock
            {
                Text = "暂无对照表",
                FontSize = 12,
                Foreground = Palette.Brush("CgFaintBrush")
            });
            return stack;
        }

        var wrap = new WrapPanel { HorizontalSpacing = 6, VerticalSpacing = 6 };
        foreach (var entry in entries)
        {
            var tb = new TextBlock { FontSize = 12 };
            tb.Inlines.Add(new Run { Text = entry.Source + "  ", Foreground = Palette.Brush("CgFaintBrush") });
            tb.Inlines.Add(new Run { Text = entry.Target, Foreground = Palette.Brush("CgTextBrush") });
            wrap.Children.Add(new Border
            {
                Background = Palette.Brush("CgFill1Brush"),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 5, 10, 5),
                Child = tb
            });
        }
        stack.Children.Add(wrap);
        if (!string.IsNullOrEmpty(note))
        {
            stack.Children.Add(new TextBlock
            {
                Text = note,
                FontSize = 12,
                Foreground = Palette.Brush("CgFaintBrush")
            });
        }
        return stack;
    }

    private void RenderCueTable()
    {
        if (viewModel is not { } vm)
            return;

        BeforeSectionHost.Children.Clear();
        if (vm.BeforeRows.Count > 0)
        {
            BeforeSectionHost.Children.Add(BuildContextToggleButton(vm.BeforeLabel, vm.BeforeOpen, () =>
            {
                if (viewModel is not null)
                    viewModel.BeforeOpen = !viewModel.BeforeOpen;
            }));
            if (vm.BeforeOpen)
            {
                foreach (var row in vm.BeforeRows)
                    BeforeSectionHost.Children.Add(BuildCueRowElement(row));
            }
        }

        ItemsGroupLabelText.Text = vm.ItemsGroupLabel;

        CueRowsHost.Children.Clear();
        foreach (var row in vm.VisibleRows)
            CueRowsHost.Children.Add(BuildCueRowElement(row));

        if (vm.HiddenCount > 0)
        {
            ShowAllRowsButton.Content = string.Create(CultureInfo.InvariantCulture, $"显示其余 {vm.HiddenCount} 条");
            ShowAllRowsButton.Visibility = Visibility.Visible;
        }
        else
        {
            ShowAllRowsButton.Visibility = Visibility.Collapsed;
        }

        AfterSectionHost.Children.Clear();
        if (vm.AfterRows.Count > 0)
        {
            AfterSectionHost.Children.Add(BuildContextToggleButton(vm.AfterLabel, vm.AfterOpen, () =>
            {
                if (viewModel is not null)
                    viewModel.AfterOpen = !viewModel.AfterOpen;
            }));
            if (vm.AfterOpen)
            {
                foreach (var row in vm.AfterRows)
                    AfterSectionHost.Children.Add(BuildCueRowElement(row));
            }
        }
    }

    private static Button BuildContextToggleButton(string label, bool open, Action onClick)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        content.Children.Add(new IconView
        {
            Kind = open ? "chevD" : "chevR",
            Size = 13,
            Foreground = Palette.Brush("CgFaintBrush")
        });
        content.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = Palette.Brush("CgFaintBrush"),
            VerticalAlignment = VerticalAlignment.Center
        });
        var btn = new Button
        {
            Style = (Style)Application.Current.Resources["CgButtonStyle"],
            Background = TransparentBrush,
            Height = double.NaN,
            Padding = new Thickness(12, 8, 12, 8),
            CornerRadius = new CornerRadius(10),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Content = content
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static UIElement BuildCueRowElement(CueRow row)
    {
        var isContext = row.Tone == CueRowTone.Context;
        var rowBg = row.Tone switch
        {
            CueRowTone.Flag => Palette.Brush("CgRowFlagBrush"),
            CueRowTone.Missing => Palette.Brush("CgRowMissBrush"),
            CueRowTone.Context => TransparentBrush,
            _ => Palette.Brush("CgFill1Brush")
        };

        var grid = new Grid { Padding = new Thickness(12, 10, 12, 10) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });

        // Col 0: Number
        var numBlock = new TextBlock
        {
            Text = row.Number,
            FontFamily = MonoFont,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = Palette.Brush("CgFaintBrush"),
            VerticalAlignment = VerticalAlignment.Top
        };
        Grid.SetColumn(numBlock, 0);
        grid.Children.Add(numBlock);

        // Col 1: Source + unlisted chips
        var srcPanel = new StackPanel { Margin = new Thickness(0, 0, 12, 0), Spacing = 4 };
        srcPanel.Children.Add(new TextBlock
        {
            Text = row.Source,
            FontSize = 13,
            LineHeight = 20,
            Foreground = isContext ? Palette.Brush("CgFaintBrush") : Palette.Brush("CgTextBrush"),
            TextWrapping = TextWrapping.Wrap
        });
        foreach (var (rid, text) in row.ReferenceLines)
        {
            var line = BuildReferenceLine(rid, text);
            line.Margin = new Thickness(0, 6, 0, 0);
            srcPanel.Children.Add(line);
        }
        if (row.ShowNoReference)
        {
            srcPanel.Children.Add(new TextBlock
            {
                Text = "没有时间上对应的官方句", FontSize = 12, TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 6, 0, 0), Foreground = Palette.Brush("CgFaintBrush"),
            });
        }
        if (row.Unlisted.Count > 0)
        {
            var unlistedWrap = new WrapPanel { HorizontalSpacing = 6, VerticalSpacing = 4 };
            foreach (var u in row.Unlisted)
            {
                var chip = new Border
                {
                    Background = Palette.Brush("CgUnlistedSoftBrush"),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(6, 1, 6, 1),
                    Child = new TextBlock
                    {
                        Text = $"unlisted: {u}",
                        FontSize = 10.5,
                        FontWeight = FontWeights.Bold,
                        Foreground = Palette.Brush("CgUnlistedBrush")
                    }
                };
                ToolTipService.SetToolTip(chip, "本地词典查不到，要求模型必须解释");
                unlistedWrap.Children.Add(chip);
            }
            srcPanel.Children.Add(unlistedWrap);
        }
        Grid.SetColumn(srcPanel, 1);
        grid.Children.Add(srcPanel);

        // Col 2: Translation + Glosses
        var transPanel = new StackPanel { Margin = new Thickness(0, 0, 12, 0), Spacing = 6 };
        if (!isContext)
        {
            if (row.ResultText == "缺失")
            {
                transPanel.Children.Add(new TextBlock
                {
                    Text = "（没有收到）",
                    FontSize = 13,
                    LineHeight = 20,
                    Foreground = Palette.Brush("CgFaintBrush")
                });
            }
            else if (row.ResultText == "未发送")
            {
                if (!string.IsNullOrEmpty(row.Translation))
                {
                    transPanel.Children.Add(new TextBlock
                    {
                        Text = row.Translation,
                        FontSize = 13,
                        LineHeight = 20,
                        Foreground = Palette.Brush("CgFaintBrush"),
                        TextWrapping = TextWrapping.Wrap
                    });
                }
            }
            else if (!string.IsNullOrEmpty(row.Translation))
            {
                transPanel.Children.Add(new TextBlock
                {
                    Text = row.Translation,
                    FontSize = 13,
                    LineHeight = 20,
                    Foreground = Palette.Brush("CgTranslationTextBrush"),
                    TextWrapping = TextWrapping.Wrap
                });
                if (!string.IsNullOrEmpty(row.RepairedTranslation))
                {
                    var repTb = new TextBlock
                    {
                        FontSize = 12,
                        LineHeight = 19,
                        TextWrapping = TextWrapping.Wrap
                    };
                    repTb.Inlines.Add(new Run { Text = "修复后：", Foreground = Palette.Brush("CgFaintBrush") });
                    repTb.Inlines.Add(new Run { Text = row.RepairedTranslation, Foreground = Palette.Brush("CgTranslationTextBrush") });
                    transPanel.Children.Add(repTb);
                }
            }

            if (row.Glosses.Count > 0)
            {
                var glossWrap = new WrapPanel { HorizontalSpacing = 5, VerticalSpacing = 5 };
                foreach (var g in row.Glosses)
                {
                    var gtb = new TextBlock
                    {
                        FontSize = 11.5,
                        TextDecorations = g.Dropped ? TextDecorations.Strikethrough : TextDecorations.None
                    };
                    gtb.Inlines.Add(new Run
                    {
                        Text = g.Term + " ",
                        FontWeight = FontWeights.SemiBold,
                        Foreground = Palette.Brush("CgTextBrush")
                    });
                    gtb.Inlines.Add(new Run
                    {
                        Text = g.Meaning,
                        Foreground = Palette.Brush("CgSubBrush")
                    });
                    var chip = new Border
                    {
                        Background = Palette.Brush("CgFill2Brush"),
                        CornerRadius = new CornerRadius(6),
                        Padding = new Thickness(8, 2, 8, 2),
                        Opacity = g.Dropped ? 0.55 : 1.0,
                        BorderBrush = g.Unlisted ? Palette.Brush("CgUnlistedLineBrush") : TransparentBrush,
                        BorderThickness = g.Unlisted ? new Thickness(1) : new Thickness(0),
                        Child = gtb
                    };
                    glossWrap.Children.Add(chip);
                }
                transPanel.Children.Add(glossWrap);
            }
        }
        Grid.SetColumn(transPanel, 2);
        grid.Children.Add(transPanel);

        // Col 3: Result
        var resPanel = new StackPanel { Spacing = 4 };
        if (isContext)
        {
            resPanel.Children.Add(new TextBlock
            {
                Text = row.ResultText,
                FontSize = 12,
                Foreground = Palette.Brush("CgFaintBrush")
            });
        }
        else
        {
            var (fg, bg) = StateBrushes(row.ResultStyle);
            var chipContent = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            if (row.ResultStyle == "ok")
                chipContent.Children.Add(new IconView { Kind = "check", Size = 11, Foreground = fg });
            chipContent.Children.Add(new TextBlock
            {
                Text = row.ResultText,
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = fg,
                VerticalAlignment = VerticalAlignment.Center
            });
            resPanel.Children.Add(new Border
            {
                Height = 22,
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(9, 0, 9, 0),
                Background = bg,
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = chipContent
            });

            if (row.SourceTag is { } tag)
                resPanel.Children.Add(BuildSourceTag(tag, row.SourceStyle));

            if (!string.IsNullOrEmpty(row.ResultNote))
            {
                resPanel.Children.Add(new TextBlock
                {
                    Text = row.ResultNote,
                    FontSize = 11.5,
                    LineHeight = 17,
                    Foreground = Palette.Brush("CgFaintBrush"),
                    TextWrapping = TextWrapping.Wrap
                });
            }
        }
        Grid.SetColumn(resPanel, 3);
        grid.Children.Add(resPanel);

        return new Border
        {
            Background = rowBg,
            CornerRadius = new CornerRadius(10),
            Child = grid
        };
    }

    private static FrameworkElement BuildReferenceLine(string rid, string text)
    {
        var line = new Grid { ColumnSpacing = 6 };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        line.Children.Add(new TextBlock
        {
            Text = rid, FontFamily = MonoFont, FontSize = 11, FontWeight = FontWeights.SemiBold,
            Foreground = Palette.Brush("CgRefBrush"),
        });
        var subtitle = new TextBlock
        {
            Text = text, FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = Palette.Brush("CgSubBrush"),
        };
        Grid.SetColumn(subtitle, 1);
        line.Children.Add(subtitle);
        return line;
    }

    private static Border BuildSourceTag(string tag, string style)
    {
        var (foreground, background) = style switch
        {
            "official" => ("CgRefBrush", "CgRefSoftBrush"),
            "own" => ("CgWarningBrush", "CgWarningSoftBrush"),
            _ => ("CgFaintBrush", "CgFill1Brush"),
        };
        return new Border
        {
            Margin = new Thickness(0, 6, 0, 0), Padding = new Thickness(8, 2, 8, 2),
            CornerRadius = new CornerRadius(10), HorizontalAlignment = HorizontalAlignment.Left,
            Background = Palette.Brush(background),
            Child = new TextBlock { Text = tag, FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = Palette.Brush(foreground) },
        };
    }

    private void RenderSeriesResult(SeriesResultView? view)
    {
        SeriesResultViewHost.Children.Clear();
        if (view is null)
            return;

        if (!string.IsNullOrEmpty(view.ParseError))
        {
            var errRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
            var (fg, bg) = StateBrushes("bad");
            errRow.Children.Add(new Border
            {
                Height = 22,
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(9, 0, 9, 0),
                Background = bg,
                Child = new TextBlock { Text = "解析失败", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = fg, VerticalAlignment = VerticalAlignment.Center }
            });
            errRow.Children.Add(new TextBlock
            {
                Text = $"{view.ParseError}（正文见“原始数据”页）",
                FontSize = 13,
                Foreground = Palette.Brush("CgSubBrush"),
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            });
            SeriesResultViewHost.Children.Add(errRow);
        }

        SeriesResultViewHost.Children.Add(BuildSeriesSection("剧情背景", BuildSpoilerPanel(view.Background, "点击显示或隐藏剧情背景。")));
        SeriesResultViewHost.Children.Add(BuildSeriesSection("人名术语对照表", BuildGlossaryPanel(view.Glossary, null)));

        var searchStack = new StackPanel { Spacing = 6 };
        if (view.SearchLines.Count == 0)
        {
            searchStack.Children.Add(new TextBlock
            {
                Text = "这次没有联网搜索",
                FontSize = 13,
                Foreground = Palette.Brush("CgFaintBrush")
            });
        }
        else
        {
            foreach (var line in view.SearchLines)
            {
                searchStack.Children.Add(new TextBlock
                {
                    Text = line,
                    FontSize = 13,
                    Foreground = Palette.Brush("CgSubBrush"),
                    TextWrapping = TextWrapping.Wrap
                });
            }
        }
        SeriesResultViewHost.Children.Add(BuildSeriesSection("联网搜索", searchStack));
    }

    private static UIElement BuildSeriesSection(string title, UIElement body)
    {
        var stack = new StackPanel { Spacing = 10 };
        stack.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = Palette.Brush("CgSubBrush")
        });
        stack.Children.Add(new Border
        {
            Background = Palette.Brush("CgFill1Brush"),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(16, 14, 16, 14),
            Child = body
        });
        return stack;
    }

    private void RenderRawRequest()
    {
        if (viewModel is not { } vm)
            return;

        RequestSizeText.Text = vm.RequestSize;
        syncingSwitches = true;
        try { RequestModeSwitch.SelectedIndex = vm.ExpandUser ? 0 : 1; }
        finally { syncingSwitches = false; }
        RequestRepeater.ItemsSource = vm.RequestLines;
    }

    private void RenderRawResponse()
    {
        if (viewModel is not { } vm)
            return;

        ResponseLabelText.Text = vm.ResponseLabel;
        syncingSwitches = true;
        try { ResponseModeSwitch.SelectedIndex = vm.ShowStream ? 1 : 0; }
        finally { syncingSwitches = false; }
        ResponseRepeater.ItemsSource = vm.ResponseLines;
    }

    private void RenderFooter()
    {
        if (viewModel is not { } vm)
            return;

        var hasPath = !string.IsNullOrEmpty(vm.FilePath);
        FilePathChip.Visibility = hasPath ? Visibility.Visible : Visibility.Collapsed;
        OpenFolderButton.Visibility = hasPath ? Visibility.Visible : Visibility.Collapsed;
        FilePathText.Text = vm.FilePathShort;
        if (hasPath)
            ToolTipService.SetToolTip(FilePathChip, vm.FilePath);
    }

    private void OnOverlaySizeChanged(object sender, SizeChangedEventArgs e)
    {
        var narrow = e.NewSize.Width < 980;
        if (narrow == isNarrow)
            return;
        isNarrow = narrow;
        ApplyResponsiveLayout();
        if (viewModel is not null && string.IsNullOrEmpty(viewModel.LoadError))
        {
            RenderStats();
            RenderRequestParts();
        }
    }

    private void ApplyResponsiveLayout()
    {
        UpdateAttemptBarPlacement();

        if (isNarrow)
        {
            ProcessLeftCol.Width = new GridLength(1, GridUnitType.Star);
            ProcessRightCol.Width = new GridLength(0);
            Grid.SetRow(CardsColumn, 1);
            Grid.SetColumn(CardsColumn, 0);

            RawLeftCol.Width = new GridLength(1, GridUnitType.Star);
            RawRightCol.Width = new GridLength(0);
            RawRow0.Height = new GridLength(1, GridUnitType.Star);
            RawRow1.Height = new GridLength(1, GridUnitType.Star);
            Grid.SetRow(RawResponsePane, 1);
            Grid.SetColumn(RawResponsePane, 0);
        }
        else
        {
            ProcessLeftCol.Width = new GridLength(1.35, GridUnitType.Star);
            ProcessRightCol.Width = new GridLength(1, GridUnitType.Star);
            Grid.SetRow(CardsColumn, 0);
            Grid.SetColumn(CardsColumn, 1);

            RawLeftCol.Width = new GridLength(1, GridUnitType.Star);
            RawRightCol.Width = new GridLength(1, GridUnitType.Star);
            RawRow0.Height = new GridLength(1, GridUnitType.Star);
            RawRow1.Height = GridLength.Auto;
            Grid.SetRow(RawResponsePane, 0);
            Grid.SetColumn(RawResponsePane, 1);
        }
    }

    private void UpdateAttemptBarPlacement()
    {
        var hasAttempts = viewModel is { Attempts.Count: > 0 } && string.IsNullOrEmpty(viewModel.LoadError);
        if (!hasAttempts)
        {
            AttemptBarBorder.Visibility = Visibility.Collapsed;
            AttemptBarNarrowHost.Visibility = Visibility.Collapsed;
            return;
        }

        if (isNarrow)
        {
            if (AttemptBarBorder.Parent == HeaderRight)
            {
                HeaderRight.Children.Remove(AttemptBarBorder);
                AttemptBarNarrowHost.Child = AttemptBarBorder;
            }
            AttemptBarBorder.Visibility = Visibility.Visible;
            AttemptBarNarrowHost.Visibility = Visibility.Visible;
        }
        else
        {
            if (AttemptBarNarrowHost.Child == AttemptBarBorder)
            {
                AttemptBarNarrowHost.Child = null;
                HeaderRight.Children.Insert(0, AttemptBarBorder);
            }
            AttemptBarBorder.Visibility = Visibility.Visible;
            AttemptBarNarrowHost.Visibility = Visibility.Collapsed;
        }
    }

    private void PlayOpenAnimation()
    {
        if (Motion.IsReduced)
        {
            SheetBorder.Opacity = 1;
            SheetTransform.ScaleX = 1;
            SheetTransform.ScaleY = 1;
            SheetTransform.TranslateY = 0;
            return;
        }

        var dur = TimeSpan.FromMilliseconds(250);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        var sb = new Storyboard();
        AddAnim(sb, SheetBorder, "Opacity", 0, 1, dur, ease);
        AddAnim(sb, SheetTransform, "ScaleX", 0.985, 1, dur, ease);
        AddAnim(sb, SheetTransform, "ScaleY", 0.985, 1, dur, ease);
        AddAnim(sb, SheetTransform, "TranslateY", 12, 0, dur, ease);
        sb.Begin();
    }

    private static void AddAnim(Storyboard sb, DependencyObject target, string prop, double from, double to, TimeSpan dur, EasingFunctionBase ease)
    {
        var a = new DoubleAnimation { From = from, To = to, Duration = dur, EasingFunction = ease };
        Storyboard.SetTarget(a, target);
        Storyboard.SetTargetProperty(a, prop);
        sb.Children.Add(a);
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnCueFilterChanged(object? sender, int index)
    {
        if (syncingSwitches || viewModel is null)
            return;
        viewModel.Filter = index switch
        {
            1 => CueFilter.Attention,
            2 => CueFilter.Glosses,
            3 => CueFilter.Official,
            4 => CueFilter.Own,
            5 => CueFilter.Unmarked,
            _ => CueFilter.All
        };
    }

    private void OnShowAllRowsClick(object sender, RoutedEventArgs e) => viewModel?.ShowAll();

    private void OnRequestModeChanged(object? sender, int index)
    {
        if (syncingSwitches || viewModel is null)
            return;
        viewModel.ExpandUser = index == 0;
    }

    private void OnResponseModeChanged(object? sender, int index)
    {
        if (syncingSwitches || viewModel is null)
            return;
        viewModel.ShowStream = index == 1;
    }

    private void OnCopyRequestClick(object sender, RoutedEventArgs e)
    {
        if (viewModel is null)
            return;
        CopyToClipboard(viewModel.CopyRequest());
    }

    private void OnCopyResponseClick(object sender, RoutedEventArgs e)
    {
        if (viewModel is null)
            return;
        CopyToClipboard(viewModel.CopyResponse());
    }

    private void CopyToClipboard(string text)
    {
        try
        {
            var pkg = new DataPackage();
            pkg.SetText(text);
            Clipboard.SetContent(pkg);
            _ = ShowCopyToastAsync();
        }
        catch
        {
            // Ignore clipboard errors.
        }
    }

    private async Task ShowCopyToastAsync()
    {
        CancelToast();
        var cts = new CancellationTokenSource();
        toastCts = cts;
        CopyToast.Visibility = Visibility.Visible;
        try
        {
            await Task.Delay(1500, cts.Token);
            CopyToast.Visibility = Visibility.Collapsed;
        }
        catch (OperationCanceledException)
        {
            // Replaced by newer toast or closed.
        }
    }

    private void OnOpenFolderClick(object sender, RoutedEventArgs e)
    {
        var path = viewModel?.FilePath;
        if (string.IsNullOrEmpty(path))
            return;
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = false });
        }
        catch
        {
            // Ignore shell launch failures.
        }
    }

    private static void AppendFormattedInlines(InlineCollection inlines, string text)
    {
        var i = 0;
        var len = text.Length;
        while (i < len)
        {
            var nextCode = text.IndexOf('`', i);
            var nextBold = text.IndexOf("**", i, StringComparison.Ordinal);

            var next = -1;
            var isCode = false;
            if (nextCode >= 0 && (nextBold < 0 || nextCode < nextBold))
            {
                next = nextCode;
                isCode = true;
            }
            else if (nextBold >= 0)
            {
                next = nextBold;
            }

            if (next < 0)
            {
                inlines.Add(new Run { Text = text[i..] });
                break;
            }

            if (next > i)
                inlines.Add(new Run { Text = text[i..next] });

            if (isCode)
            {
                var end = text.IndexOf('`', next + 1);
                if (end < 0)
                {
                    inlines.Add(new Run { Text = text[next..] });
                    break;
                }
                inlines.Add(new Run
                {
                    Text = text[(next + 1)..end],
                    FontFamily = MonoFont,
                    FontSize = 12,
                    Foreground = Palette.Brush("CgTextBrush")
                });
                i = end + 1;
            }
            else
            {
                var end = text.IndexOf("**", next + 2, StringComparison.Ordinal);
                if (end < 0)
                {
                    inlines.Add(new Run { Text = text[next..] });
                    break;
                }
                inlines.Add(new Run
                {
                    Text = text[(next + 2)..end],
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Palette.Brush("CgTextBrush")
                });
                i = end + 2;
            }
        }
    }

    private static (Brush Fg, Brush Bg) StateBrushes(string style) => style switch
    {
        "ok" => (Palette.Brush("CgSuccessBrush"), Palette.Brush("CgSuccessSoftBrush")),
        "run" => (Palette.Brush("CgAccentBrush"), Palette.Brush("CgAccentSoftBrush")),
        "bad" => (Palette.Brush("CgDangerBrush"), Palette.Brush("CgDangerSoftBrush")),
        "warn" => (Palette.Brush("CgWarningBrush"), Palette.Brush("CgWarningSoftBrush")),
        _ => (Palette.Brush("CgSubBrush"), Palette.Brush("CgFill2Brush"))
    };

    private static Brush DotBrush(string style) => style switch
    {
        "ok" => Palette.Brush("CgSuccessBrush"),
        "warn" => Palette.Brush("CgWarningBrush"),
        _ => Palette.Brush("CgDangerBrush")
    };

    private static Brush SliceBrush(int colorIndex) => Palette.Brush(colorIndex switch
    {
        1 => "CgTraceC1Brush",
        2 => "CgTraceC2Brush",
        3 => "CgTraceC3Brush",
        4 => "CgTraceC4Brush",
        5 => "CgTraceC5Brush",
        6 => "CgTraceC6Brush",
        8 => "CgRefBrush",
        9 => "CgTraceBgBrush",
        _ => "CgTraceC7Brush"
    });

    private static Brush CodeBrush(CodeKind kind) => Palette.Brush(kind switch
    {
        CodeKind.Key => "CgCodeKeyBrush",
        CodeKind.String => "CgCodeStringBrush",
        CodeKind.Number => "CgCodeNumberBrush",
        CodeKind.Literal => "CgCodeLiteralBrush",
        CodeKind.Header => "CgCodeHeaderBrush",
        CodeKind.Comment or CodeKind.Time => "CgFaintBrush",
        CodeKind.Redacted => "CgSubBrush",
        _ => "CgCodePlainBrush"
    });

    private sealed class CodeLineElementFactory : IElementFactory
    {
        public UIElement GetElement(ElementFactoryGetArgs args)
        {
            if (args.Data is not CodeLine line)
                return new TextBlock { Height = 20 };

            var hasRedacted = line.Spans.Any(s => s.Kind == CodeKind.Redacted);
            if (!hasRedacted)
            {
                var tb = new TextBlock
                {
                    FontFamily = MonoFont,
                    FontSize = 12,
                    LineHeight = 20,
                    MinHeight = 20,
                    TextWrapping = TextWrapping.NoWrap
                };
                foreach (var span in line.Spans)
                    tb.Inlines.Add(new Run { Text = span.Text, Foreground = CodeBrush(span.Kind) });
                return tb;
            }

            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                MinHeight = 20
            };
            foreach (var span in line.Spans)
            {
                if (span.Kind == CodeKind.Redacted)
                {
                    panel.Children.Add(new Border
                    {
                        Background = Palette.Brush("CgCodeRedactedBrush"),
                        CornerRadius = new CornerRadius(4),
                        Padding = new Thickness(4, 0, 4, 0),
                        VerticalAlignment = VerticalAlignment.Center,
                        Child = new TextBlock
                        {
                            Text = span.Text,
                            FontFamily = MonoFont,
                            FontSize = 12,
                            LineHeight = 20,
                            Foreground = Palette.Brush("CgSubBrush")
                        }
                    });
                }
                else
                {
                    panel.Children.Add(new TextBlock
                    {
                        Text = span.Text,
                        FontFamily = MonoFont,
                        FontSize = 12,
                        LineHeight = 20,
                        Foreground = CodeBrush(span.Kind),
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }
            }
            return panel;
        }

        public void RecycleElement(ElementFactoryRecycleArgs args)
        {
        }
    }
}
