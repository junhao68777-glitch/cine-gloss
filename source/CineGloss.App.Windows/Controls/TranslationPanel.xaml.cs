using System.ComponentModel;
using System.Globalization;
using CineGloss.App.Windows.Files;
using CineGloss.App.Windows.Input;
using CineGloss.Core.SeriesContext;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Player.Translation;
using CineGloss.Presentation.Settings;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace CineGloss.App.Windows.Controls;

public sealed partial class TranslationPanel : UserControl
{
    private static readonly SolidColorBrush OkBrush = new(Color.FromArgb(0xFF, 0x3C, 0xCF, 0x7F));
    private static readonly SolidColorBrush OkBg = new(Color.FromArgb(0x2E, 0x3C, 0xCF, 0x7F));
    private static readonly SolidColorBrush RunBrush = new(Color.FromArgb(0xFF, 0x4C, 0x7D, 0xFF));
    private static readonly SolidColorBrush RunBg = new(Color.FromArgb(0x2E, 0x4C, 0x7D, 0xFF));
    private static readonly SolidColorBrush BadBrush = new(Color.FromArgb(0xFF, 0xFF, 0x6B, 0x6B));
    private static readonly SolidColorBrush BadBg = new(Color.FromArgb(0x2E, 0xFF, 0x6B, 0x6B));
    private static readonly SolidColorBrush WarnBrush = new(Color.FromArgb(0xFF, 0xF2, 0xB0, 0x40));
    private static readonly SolidColorBrush WarnBg = new(Color.FromArgb(0x2E, 0xF2, 0xB0, 0x40));
    private static readonly SolidColorBrush WaitBrush = new(Color.FromArgb(0xFF, 0x9A, 0x9A, 0xA6));
    private static readonly SolidColorBrush WaitBg = new(Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF));
    private static readonly SolidColorBrush RowBg = new(Color.FromArgb(0x12, 0xFF, 0xFF, 0xFF));
    private static readonly SolidColorBrush CurrentBorderBrush = new(Color.FromArgb(0x99, 0x4C, 0x7D, 0xFF));
    private static readonly SolidColorBrush TransparentBrush = new(Colors.Transparent);
    private static readonly SolidColorBrush WhiteBrush = new(Colors.White);
    private static readonly SolidColorBrush MutedBrush = new(Color.FromArgb(0xFF, 0x9A, 0x9A, 0xA6));
    private static readonly SolidColorBrush SubtleBrush = new(Color.FromArgb(0xFF, 0x7C, 0x7C, 0x86));

    private readonly HashSet<string> expandedLabels = new(StringComparer.Ordinal);
    private TranslationPanelViewModel? viewModel;
    private TranslationModelChoice? modelChoice;
    private bool syncingModel;
    private SeriesContextRecord? renderedContext;
    private bool askingSearchConsent;

    public event EventHandler? GoToSettingsRequested;
    public event EventHandler? RetranslateRequested;
    public event Action<string>? ToastRequested;

    private readonly KeyedRows<QueueRowItem, QueueRowView> queueRows;

    public TranslationPanel()
    {
        InitializeComponent();
        queueRows = new KeyedRows<QueueRowItem, QueueRowView>(
            QueueListHost, item => item.MediaId, CreateQueueRow, UpdateQueueRow, row => row.Root);
        FocusDriver.Track(MoreMenu);
    }

    public void FocusMainAction()
    {
        if (MainActionButton is { Visibility: Visibility.Visible, IsEnabled: true } && MainActionButton.Focus(FocusState.Keyboard))
            return;
        (FocusManager.FindFirstFocusableElement(this) as Control)?.Focus(FocusState.Keyboard);
    }

    public void Bind(TranslationPanelViewModel? vm)
    {
        if (viewModel is not null)
            viewModel.PropertyChanged -= OnViewModelChanged;
        viewModel = vm;
        ContextSection.IsExpanded = false;
        ResetSpoiler();
        if (viewModel is not null)
            viewModel.PropertyChanged += OnViewModelChanged;
        Render();
    }

    public void BindModelChoice(TranslationModelChoice? choice)
    {
        if (modelChoice is not null)
            modelChoice.PropertyChanged -= OnModelChoiceChanged;
        modelChoice = choice;
        ModelSection.Visibility = choice is null ? Visibility.Collapsed : Visibility.Visible;
        if (choice is null)
            return;
        choice.PropertyChanged += OnModelChoiceChanged;
        SyncModelOptions();
        SyncModelLock();
    }

    private void OnModelChoiceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TranslationModelChoice.IsLocked) or nameof(TranslationModelChoice.HintText))
            SyncModelLock();
        else
            SyncModelOptions();
    }

    private void SyncModelOptions()
    {
        if (modelChoice is not { } choice)
            return;
        syncingModel = true;
        try
        {
            var options = choice.ModelOptions;
            ModelPicker.ItemsSource = options;
            ModelPicker.SelectedItem = options.Contains(choice.Model, StringComparer.Ordinal) ? choice.Model : null;
            ModelPicker.Text = choice.Model;
            var efforts = choice.EffortOptions;
            EffortPicker.ItemsSource = efforts;
            EffortPicker.SelectedItem = efforts.FirstOrDefault(o => o.Value == choice.ReasoningEffort) ?? efforts[0];
        }
        finally
        {
            syncingModel = false;
        }
    }

    private void SyncModelLock()
    {
        if (modelChoice is not { } choice)
            return;
        ModelPicker.IsEnabled = !choice.IsLocked;
        EffortPicker.IsEnabled = !choice.IsLocked;
        ModelHint.Text = choice.HintText;
    }

    private async void OnModelDropDownOpened(object? sender, object e)
    {
        if (modelChoice is { } choice)
            await choice.LoadModelsAsync(CancellationToken.None);
    }

    private void OnModelSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!syncingModel && ModelPicker.SelectedItem is string model)
            modelChoice?.SetModel(model);
    }

    private void OnModelTextSubmitted(ComboBox sender, ComboBoxTextSubmittedEventArgs args)
    {
        if (!syncingModel)
            modelChoice?.SetModel(args.Text);
    }

    private void OnModelLostFocus(object sender, RoutedEventArgs e)
    {
        if (syncingModel || modelChoice is not { } choice)
            return;
        choice.SetModel(ModelPicker.Text);
        if (ModelPicker.Text != choice.Model)
            SyncModelOptions();
    }

    private void OnEffortSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!syncingModel && EffortPicker.SelectedItem is SettingOption<string?> option)
            modelChoice?.SetEffort(option.Value);
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e) => Render();

    private void Render()
    {
        if (viewModel is not { } vm)
            return;

        NotConfiguredBanner.Visibility = vm.ShowNotConfigured ? Visibility.Visible : Visibility.Collapsed;
        ConfigErrorBanner.Visibility = string.IsNullOrEmpty(vm.ConfigurationErrorText) ? Visibility.Collapsed : Visibility.Visible;
        ConfigErrorText.Text = vm.ConfigurationErrorText ?? "";

        TitleText.Text = vm.Title;
        DescriptionText.Text = vm.Description;
        ProgressLabel.Text = vm.ProgressText;
        MainActionButton.Content = vm.MainButtonText;
        MainActionButton.IsEnabled = vm.IsMainEnabled;
        RetranslateMenuItem.IsEnabled = vm.CanRetranslate;
        ExportMenuItem.IsEnabled = vm.CanExport;

        DrawSegments(vm.Segments);
        RenderStats(vm.Stats);
        RenderContext(vm);
        RenderBatchRows(vm.Rows);
        RenderQueue(vm.Queue);
    }

    private async void OnExportClick(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuFlyoutItem { Tag: string extension } || viewModel is not { } vm)
            return;
        try
        {
            if (vm.Export(extension) is not { } file)
                return;
            var windowId = ((App)Application.Current).MainWindow.AppWindow.Id;
            if (await new SubtitleExportPicker().SaveAsync(windowId, file) is { } name && viewModel == vm)
                ToastRequested?.Invoke($"已导出：{name}");
        }
        catch (Exception)
        {
            if (viewModel == vm)
                ToastRequested?.Invoke("导出失败");
        }
    }

    private void OnSummarySegmentsSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (viewModel is not null)
            DrawSegments(viewModel.Segments);
    }

    private void DrawSegments(IReadOnlyList<ProgressSegment> segments)
    {
        SummarySegmentsCanvas.Children.Clear();
        var width = SummarySegmentsCanvas.ActualWidth;
        if (width <= 0 || segments.Count == 0)
            return;
        foreach (var seg in segments)
        {
            var rect = new Rectangle
            {
                Width = Math.Max(2, seg.Width * width),
                Height = 6,
                Fill = seg.Kind switch
                {
                    SegmentKind.Done => OkBrush,
                    SegmentKind.Active => RunBrush,
                    _ => BadBrush
                }
            };
            Canvas.SetLeft(rect, seg.Start * width);
            Canvas.SetTop(rect, 0);
            SummarySegmentsCanvas.Children.Add(rect);
        }
    }

    private void RenderStats(IReadOnlyList<string> stats)
    {
        StatsGrid.Children.Clear();
        StatsGrid.ColumnDefinitions.Clear();
        StatsGrid.RowDefinitions.Clear();
        if (stats.Count == 0)
            return;

        StatsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        StatsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var rows = (stats.Count + 1) / 2;
        for (var r = 0; r < rows; r++)
            StatsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        for (var i = 0; i < stats.Count; i++)
        {
            var tb = new TextBlock
            {
                Text = stats[i],
                FontSize = 11,
                Foreground = MutedBrush,
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetRow(tb, i / 2);
            Grid.SetColumn(tb, i % 2);
            StatsGrid.Children.Add(tb);
        }
    }

    private void RenderBatchRows(IReadOnlyList<BatchRowItem> rows)
    {
        BatchListHost.Children.Clear();
        EmptyRowsText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        foreach (var row in rows)
        {
            var expanded = expandedLabels.Contains(row.Label);
            var (fg, bg) = row.StateStyle switch
            {
                "ok" => (OkBrush, OkBg),
                "run" => (RunBrush, RunBg),
                "bad" => (BadBrush, BadBg),
                "warn" => (WarnBrush, WarnBg),
                _ => (WaitBrush, WaitBg)
            };

            var stack = new StackPanel { Spacing = 6 };
            var header = new Grid { ColumnSpacing = 8 };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var labelTb = new TextBlock { Text = row.Label, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = WhiteBrush, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(labelTb, 0);
            header.Children.Add(labelTb);

            var badge = new Border
            {
                Background = bg,
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 1, 6, 1),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = row.StateText, FontSize = 11, Foreground = fg }
            };
            Grid.SetColumn(badge, 1);
            header.Children.Add(badge);

            var rangePanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            rangePanel.Children.Add(new TextBlock { Text = row.RangeText, FontSize = 12, Foreground = MutedBrush });
            if (row.IsCurrent)
            {
                rangePanel.Children.Add(new Border
                {
                    Background = RunBg,
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(5, 1, 5, 1),
                    Child = new TextBlock { Text = "当前播放位置", FontSize = 10, Foreground = RunBrush }
                });
            }
            Grid.SetColumn(rangePanel, 2);
            header.Children.Add(rangePanel);

            if (!string.IsNullOrEmpty(row.MetaText))
            {
                var metaTb = new TextBlock { Text = row.MetaText, FontSize = 11, Foreground = SubtleBrush, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(metaTb, 3);
                header.Children.Add(metaTb);
            }

            stack.Children.Add(header);

            if (expanded)
            {
                stack.Children.Add(new TextBlock { Text = row.DetailText, FontSize = 11, Foreground = MutedBrush, TextWrapping = TextWrapping.Wrap });
                foreach (var p in row.Preview)
                    stack.Children.Add(new TextBlock { Text = p, FontSize = 11, Foreground = WhiteBrush, TextTrimming = TextTrimming.CharacterEllipsis });
                foreach (var f in row.FailureLines)
                    stack.Children.Add(new TextBlock { Text = f, FontSize = 11, Foreground = BadBrush, TextWrapping = TextWrapping.Wrap });
                if (row.CanRetry)
                {
                    var rawLabel = row.Label.TrimStart('#');
                    var retryBtn = new Button { Content = "重试此批", FontSize = 11, Padding = new Thickness(10, 4, 10, 4), HorizontalAlignment = HorizontalAlignment.Left };
                    retryBtn.Click += (_, _) => viewModel?.RetryBatch(rawLabel);
                    stack.Children.Add(retryBtn);
                }
            }

            var card = new Border
            {
                Background = RowBg,
                BorderBrush = row.IsCurrent ? CurrentBorderBrush : TransparentBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8, 10, 8),
                Child = stack
            };
            var rowLabel = row.Label;
            card.Tapped += (_, _) =>
            {
                if (!expandedLabels.Add(rowLabel))
                    expandedLabels.Remove(rowLabel);
                Render();
            };
            BatchListHost.Children.Add(card);
        }
    }

    private void RenderQueue(IReadOnlyList<QueueRowItem> items)
    {
        if (items.Count == 0)
        {
            queueRows.Clear();
            QueueListHost.Children.Add(new TextBlock { Text = "当前没有后台翻译任务", FontSize = 12, Foreground = SubtleBrush });
            return;
        }
        queueRows.Show(items);
    }

    private static QueueRowView CreateQueueRow(QueueRowItem item)
    {
        var stack = new StackPanel { Spacing = 4 };
        var top = new Grid { ColumnSpacing = 8 };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var name = new TextBlock { FontSize = 12, Foreground = WhiteBrush, TextTrimming = TextTrimming.CharacterEllipsis };
        Grid.SetColumn(name, 0);
        top.Children.Add(name);
        var status = new TextBlock { FontSize = 11, Foreground = MutedBrush };
        Grid.SetColumn(status, 1);
        top.Children.Add(status);
        stack.Children.Add(top);
        var bar = new ProgressBar { Maximum = 1, Height = 3 };
        stack.Children.Add(bar);
        return new QueueRowView(stack, name, status, bar);
    }

    private static void UpdateQueueRow(QueueRowView row, QueueRowItem item)
    {
        row.Name.Text = item.Title;
        row.Status.Text = item.StatusText;
        row.Bar.Value = item.Progress;
    }

    private sealed record QueueRowView(StackPanel Root, TextBlock Name, TextBlock Status, ProgressBar Bar);

    private void RenderContext(TranslationPanelViewModel vm)
    {
        ContextSection.Visibility = vm.ContextStatus is null ? Visibility.Collapsed : Visibility.Visible;
        ContextStatus.Text = vm.ContextStatus ?? "";
        ContextSources.Text = vm.ContextSourcesText ?? "";
        ContextContent.Visibility = vm.ContextRecord is null ? Visibility.Collapsed : Visibility.Visible;
        if (ReferenceEquals(renderedContext, vm.ContextRecord))
            return;

        renderedContext = vm.ContextRecord;
        ResetSpoiler();
        GlossaryRows.Children.Clear();
        BackgroundText.Text = renderedContext?.Background ?? "";
        if (renderedContext is not { Glossary.Count: > 0 } context)
            return;

        AddGlossaryRow("原文", "译名", "备注", header: true);
        foreach (var entry in context.Glossary)
            AddGlossaryRow(entry.Source, entry.Target, entry.Note ?? "", header: false);
    }

    private void AddGlossaryRow(string source, string target, string note, bool header)
    {
        var row = new Grid { ColumnSpacing = 6 };
        foreach (var (text, column) in new[] { source, target, note }.Select((text, column) => (text, column)))
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var cell = new TextBlock
            {
                Text = text,
                FontSize = 12,
                Foreground = header ? MutedBrush : WhiteBrush,
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetColumn(cell, column);
            row.Children.Add(cell);
        }
        GlossaryRows.Children.Add(row);
    }

    private void ResetSpoiler()
    {
        BackgroundToggle.IsChecked = false;
        RenderSpoiler(revealed: false);
    }

    private void OnBackgroundToggle(object sender, RoutedEventArgs e) =>
        RenderSpoiler(BackgroundToggle.IsChecked == true);

    private void RenderSpoiler(bool revealed)
    {
        BackgroundToggle.Content = revealed ? "隐藏剧情背景" : "剧情背景（可能剧透，点击显示）";
        BackgroundText.Opacity = revealed ? 1 : 0.15;
        BackgroundCover.Visibility = revealed ? Visibility.Collapsed : Visibility.Visible;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(
            BackgroundText, revealed ? Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Content : Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
    }

    public async Task StartWithSearchConsentAsync(TranslationJobRequest request)
    {
        if (viewModel is not { } vm || askingSearchConsent)
            return;
        bool? searchDecision = null;
        if (vm.NeedsSearchConsent(request) && request.Series is { } series)
        {
            askingSearchConsent = true;
            try
            {
                var year = series.Year?.ToString(CultureInfo.InvariantCulture) ?? "无";
                var season = series.Season?.ToString(CultureInfo.InvariantCulture) ?? "无";
                var dialog = new ContentDialog
                {
                    XamlRoot = XamlRoot,
                    RequestedTheme = ElementTheme.Dark,
                    Title = "联网搜索剧集资料",
                    Content = $"将向 DeepSeek 搜索服务发送：剧名“{series.Title}”、年份“{year}”、季号“{season}”，用来查找官方中文译名。不会发送字幕内容和文件路径。",
                    PrimaryButtonText = "允许并记住",
                    CloseButtonText = "这次不搜索",
                    DefaultButton = ContentDialogButton.Close
                };
                searchDecision = await dialog.ShowAsync() == ContentDialogResult.Primary;
            }
            finally
            {
                askingSearchConsent = false;
            }
        }
        if (ReferenceEquals(viewModel, vm))
            vm.Start(request, searchDecision);
    }

    private async void OnMainActionClick(object sender, RoutedEventArgs e)
    {
        if (viewModel?.CreateMainRequest() is { } request)
            await StartWithSearchConsentAsync(request);
        else if (viewModel?.ExecuteMain() is { } toast)
            ToastRequested?.Invoke(toast);
    }

    private void OnRetranslateClick(object sender, RoutedEventArgs e) =>
        RetranslateRequested?.Invoke(this, EventArgs.Empty);

    private void OnGoToSettingsClick(object sender, RoutedEventArgs e) =>
        GoToSettingsRequested?.Invoke(this, EventArgs.Empty);

    private void OnFilterClick(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton btn || btn.Tag is not string tag || viewModel is null)
            return;
        FilterAll.IsChecked = tag == "All";
        FilterActive.IsChecked = tag == "Active";
        FilterFailed.IsChecked = tag == "Failed";
        FilterDone.IsChecked = tag == "Done";
        viewModel.Filter = tag switch
        {
            "Active" => BatchFilter.Active,
            "Failed" => BatchFilter.Failed,
            "Done" => BatchFilter.Done,
            _ => BatchFilter.All
        };
    }
}
