using System.ComponentModel;
using System.Globalization;
using CineGloss.App.Windows.Files;
using CineGloss.App.Windows.Input;
using CineGloss.App.Windows.Themes;
using CineGloss.Core.SeriesContext;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Player.Translation;
using CineGloss.Presentation.Player.Translation.Trace;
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
    private static Brush OkBrush => Palette.Brush("CgSuccessBrush");
    private static Brush OkBg => Palette.Brush("CgSuccessSoftBrush");
    private static Brush RunBrush => Palette.Brush("CgAccentBrush");
    private static Brush RunBg => Palette.Brush("CgAccentSoftBrush");
    private static Brush BadBrush => Palette.Brush("CgDangerBrush");
    private static Brush BadBg => Palette.Brush("CgDangerSoftBrush");
    private static Brush WarnBrush => Palette.Brush("CgWarningBrush");
    private static Brush WarnBg => Palette.Brush("CgWarningSoftBrush");
    private static Brush WaitBrush => Palette.Brush("CgSubBrush");
    private static Brush WaitBg => Palette.Brush("CgFill2Brush");
    private static Brush RowBg => Palette.Brush("CgFill1Brush");
    private static Brush TextBrush => Palette.Brush("CgTextBrush");
    private static Brush MutedBrush => Palette.Brush("CgSubBrush");
    private static Brush SubtleBrush => Palette.Brush("CgFaintBrush");
    private static readonly SolidColorBrush TransparentBrush = new(Colors.Transparent);

    private readonly HashSet<string> expandedLabels = new(StringComparer.Ordinal);
    private TranslationPanelViewModel? viewModel;
    private PlayerSubtitles? subtitles;
    private PlayerReference? reference;
    private TranslationModelChoice? modelChoice;
    private bool syncingModel;
    private bool syncingReference;
    private SeriesContextRecord? renderedContext;
    private bool askingSearchConsent;
    private bool contextExpanded;
    private bool spoilerRevealed;
    private double? playhead;

    public event EventHandler? GoToSettingsRequested;
    public event EventHandler? RetranslateRequested;
    public event Action<string>? ToastRequested;
    public event Action<TraceTarget, UIElement>? TraceRequested;

    private readonly KeyedRows<TranslationJobKey, QueueRowItem, QueueRowView> queueRows;

    public TranslationPanel()
    {
        InitializeComponent();
        queueRows = new KeyedRows<TranslationJobKey, QueueRowItem, QueueRowView>(
            QueueListHost, item => item.Key, CreateQueueRow, UpdateQueueRow, row => row.Root);
        FocusDriver.Track(MoreMenu);
        FilterSwitch.Items = ["全部", "进行中", "失败", "已完成"];
        FilterSwitch.SelectedIndex = 0;
        FilterSwitch.SelectionChanged += OnFilterChanged;
    }

    /// <summary>Marks the playback position on the batch-colored bar (UX-TRN-06 ③); null hides it.</summary>
    public void SetPlayhead(double? fraction)
    {
        if (playhead == fraction)
            return;
        playhead = fraction;
        PlaceSegmentsPlayhead();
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
        SetContextExpanded(false);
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

    public void BindSubtitles(PlayerSubtitles? value)
    {
        if (subtitles is not null)
            subtitles.PropertyChanged -= OnSubtitlesChanged;
        subtitles = value;
        if (subtitles is not null)
            subtitles.PropertyChanged += OnSubtitlesChanged;
        SyncTracks();
    }

    public void BindReference(PlayerReference? value)
    {
        if (reference is not null)
            reference.Changed -= OnReferenceChanged;
        reference = value;
        if (reference is not null)
            reference.Changed += OnReferenceChanged;
        SyncReference();
    }

    private void OnReferenceChanged(object? sender, EventArgs e) => SyncReference();

    private void SyncReference()
    {
        var current = reference;
        var show = current is { IsAvailable: true } or { IsLoading: true };
        syncingReference = true;
        try
        {
            ReferencePicker.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            TrackPicker.Margin = new Thickness(0, 0, 0, show ? 8 : 14);
            ReferencePicker.Items = current is null ? [] : current.Items.Select((item, index) =>
                new DropdownItem(item.Label, item.Aside, Value: item.TrackId,
                    TriggerLabel: index == current.SelectedIndex ? current.BoxText : null,
                    SeparatorBefore: item.SeparatorBefore)).ToArray();
            ReferencePicker.SelectedIndex = current?.SelectedIndex ?? -1;
            ReferencePicker.PlaceholderText = current is { IsLoading: true } ? "正在读取字幕…" : null;
            ReferencePicker.CanOpen = current is { CanOpen: true, IsLoading: false };
            ReferencePicker.IsLocked = current?.IsLocked == true;
            var showNote = current is { IsAvailable: true, IsLoading: false };
            ReferenceNote.Visibility = showNote ? Visibility.Visible : Visibility.Collapsed;
            ReferencePicker.Margin = new Thickness(0, 0, 0, showNote ? 6 : 14);
            ReferenceNoteText.Text = current?.NoteText ?? "";
            var warning = current?.NoteIsWarning == true;
            ReferenceNoteDot.Visibility = warning ? Visibility.Visible : Visibility.Collapsed;
            ReferenceNoteText.Foreground = Palette.Brush(warning ? "CgWarningBrush" : "CgFaintBrush");
        }
        finally
        {
            syncingReference = false;
        }
    }

    private void OnReferenceSelectionChanged(object? sender, EventArgs e)
    {
        if (syncingReference || reference is not { } current)
            return;
        var index = ReferencePicker.SelectedIndex;
        if (index >= 0 && index < current.Items.Count && current.Select(current.Items[index].TrackId) is { } hint)
            ToastRequested?.Invoke(hint);
        else
            SyncReference();
    }

    private void OnSubtitlesChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PlayerSubtitles.TrackItems) or nameof(PlayerSubtitles.Status) or nameof(PlayerSubtitles.IsDisplayOnly))
            SyncTracks();
    }

    private void SyncTracks()
    {
        var tracks = subtitles?.TrackItems.Where(track => track.IsEnabled && !track.IsDisplayOnly).ToList() ?? [];
        TrackPicker.Items = tracks.Select(track =>
            new DropdownItem(track.Label, track.Badge, DropdownBox.MarkFor(track.BadgeKind), track.Id)).ToArray();
        TrackPicker.SelectedIndex = tracks.FindIndex(track => track.IsSelected);
        TrackPicker.CanOpen = tracks.Count > 1;
        TrackPicker.PlaceholderText = subtitles switch
        {
            { Status: SubtitleLoadStatus.Loading } => "正在读取字幕…",
            { IsDisplayOnly: true } => "当前显示中文字幕",
            _ => "没有可用的英文字幕轨"
        };
    }

    private void OnTrackSelectionChanged(object? sender, EventArgs e)
    {
        if (TrackPicker.SelectedItem?.Value is string id && subtitles?.SelectTrack(id) is { } hint)
            ToastRequested?.Invoke(hint);
    }

    private void OnModelChoiceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TranslationModelChoice.IsLocked) or nameof(TranslationModelChoice.ModelMenuNote))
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
            var options = choice.ModelOptions.ToList();
            ModelPicker.Items = options.Select(model => new DropdownItem(model, Value: model)).ToArray();
            ModelPicker.SelectedIndex = options.IndexOf(choice.Model);
            ModelPicker.PlaceholderText = choice.Model;
            var efforts = choice.EffortOptions;
            EffortPicker.Items = efforts.Select(option => new DropdownItem(option.Label, option.Value, Value: option.Value)).ToArray();
            EffortPicker.SelectedIndex = Math.Max(0, efforts.ToList().FindIndex(option => option.Value == choice.ReasoningEffort));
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
        ModelPicker.IsLocked = choice.IsLocked;
        EffortPicker.IsLocked = choice.IsLocked;
        ModelPicker.MenuNote = choice.ModelMenuNote;
        ModelHint.Text = choice.IsLocked ? TranslationModelChoice.LockedHint : TranslationModelChoice.IdleHint;
        ModelLockIcon.Visibility = choice.IsLocked ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnModelOpening(object? sender, EventArgs e)
    {
        if (modelChoice is { } choice)
            await choice.LoadModelsAsync(CancellationToken.None);
    }

    private void OnModelSelectionChanged(object? sender, EventArgs e)
    {
        if (!syncingModel && ModelPicker.SelectedItem?.Value is string model)
            modelChoice?.SetModel(model);
    }

    private void OnModelTextSubmitted(object? sender, string text)
    {
        if (!syncingModel)
            modelChoice?.SetModel(text);
    }

    private void OnEffortSelectionChanged(object? sender, EventArgs e)
    {
        if (!syncingModel && EffortPicker.SelectedItem is { } item)
            modelChoice?.SetEffort(item.Value as string);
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
        StatusDot.Fill = vm.StatusStyle switch
        {
            "run" => RunBrush,
            "ok" => OkBrush,
            "bad" => BadBrush,
            "warn" => WarnBrush,
            _ => SubtleBrush
        };
        PercentText.Text = vm.Percent.ToString(CultureInfo.InvariantCulture);
        CountText.Text = vm.CountText;
        MainActionButton.Content = vm.MainButtonText;
        MainActionButton.IsEnabled = vm.IsMainEnabled;
        // UX-TRN-02: accent to start or continue, danger to stop, secondary once translated.
        MainActionButton.Style = (Style)Application.Current.Resources[vm.MainAction switch
        {
            MainActionKind.Stop => "CgDangerButtonStyle",
            MainActionKind.Translated => "CgButtonStyle",
            _ => "CgAccentButtonStyle"
        }];
        MainActionButton.Height = 44;
        MainActionButton.CornerRadius = new CornerRadius(12);
        RetranslateMenuItem.IsEnabled = vm.CanRetranslate;
        ExportMenuItem.IsEnabled = vm.CanExport;

        DrawSegments(vm.Segments);
        RenderStats(vm.StatTiles);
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
        PlaceSegmentsPlayhead();
        if (width <= 0 || segments.Count == 0)
            return;
        foreach (var seg in segments)
        {
            var rect = new Rectangle
            {
                Width = Math.Max(2, seg.Width * width),
                Height = 8,
                Fill = seg.Kind switch
                {
                    SegmentKind.Done => OkBrush,
                    SegmentKind.Active => RunBrush,
                    _ => BadBrush
                }
            };
            Canvas.SetLeft(rect, seg.Start * width);
            SummarySegmentsCanvas.Children.Add(rect);
        }
    }

    private void PlaceSegmentsPlayhead()
    {
        var width = SummarySegmentsCanvas.ActualWidth;
        if (playhead is not { } at || width <= 0)
        {
            Playhead.Visibility = Visibility.Collapsed;
            return;
        }
        Playhead.Visibility = Visibility.Visible;
        Canvas.SetLeft(Playhead, Math.Clamp(at, 0, 1) * width - 1);
    }

    private void RenderStats(IReadOnlyList<StatTile> stats)
    {
        StatsGrid.Children.Clear();
        for (var i = 0; i < stats.Count && i < 4; i++)
        {
            var tile = new StackPanel { Spacing = 2 };
            tile.Children.Add(new TextBlock { Text = stats[i].Label, FontSize = 11, Foreground = SubtleBrush });
            tile.Children.Add(new TextBlock { Text = stats[i].Value, FontSize = 14, FontWeight = FontWeights.Bold, Foreground = TextBrush });
            Grid.SetColumn(tile, i);
            StatsGrid.Children.Add(tile);
        }
    }

    private void RenderBatchRows(IReadOnlyList<BatchRowItem> rows)
    {
        BatchListHost.Children.Clear();
        EmptyRowsText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        foreach (var row in rows)
        {
            var expanded = expandedLabels.Contains(row.Label);
            var (fg, bg) = StateBrushes(row.StateStyle);

            var header = new Grid { ColumnSpacing = 8, Padding = new Thickness(12, 10, 12, 10) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            header.Children.Add(new TextBlock
            {
                Text = row.Label, FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center,
                FontFamily = (FontFamily)Application.Current.Resources["CgMonoFontFamily"], Foreground = SubtleBrush
            });
            var range = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            range.Children.Add(new TextBlock { Text = row.RangeText, FontSize = 13, FontWeight = FontWeights.SemiBold });
            if (!string.IsNullOrEmpty(row.SubText))
                range.Children.Add(new TextBlock { Text = row.SubText, FontSize = 11, Foreground = SubtleBrush });
            Grid.SetColumn(range, 1);
            header.Children.Add(range);
            var chip = Chip(row.StateText, fg, bg);
            Grid.SetColumn(chip, 2);
            header.Children.Add(chip);

            var stack = new StackPanel();
            stack.Children.Add(header);
            if (row.Progress is { } progress)
            {
                var track = new Grid { Height = 3, Margin = new Thickness(12, 0, 12, 10), CornerRadius = new CornerRadius(2), Background = WaitBg };
                track.Children.Add(new Border { Background = RunBrush, HorizontalAlignment = HorizontalAlignment.Left, Width = 0, Tag = progress });
                track.SizeChanged += (sender, _) =>
                {
                    var host = (Grid)sender;
                    if (host.Children[0] is Border fill && fill.Tag is double share)
                        fill.Width = host.ActualWidth * share;
                };
                stack.Children.Add(track);
            }
            if (expanded)
                stack.Children.Add(BuildBatchBody(row));

            var card = new Border
            {
                Background = RowBg,
                BorderBrush = row.IsCurrent ? RunBrush : TransparentBrush,
                BorderThickness = new Thickness(row.IsCurrent ? 1.5 : 0),
                CornerRadius = new CornerRadius(12),
                Child = stack
            };
            var rowLabel = row.Label;
            header.Tapped += (_, _) =>
            {
                if (!expandedLabels.Add(rowLabel))
                    expandedLabels.Remove(rowLabel);
                Render();
            };
            BatchListHost.Children.Add(card);
        }
    }

    private StackPanel BuildBatchBody(BatchRowItem row)
    {
        var body = new StackPanel { Spacing = 10, Padding = new Thickness(12, 0, 12, 12) };
        var steps = new WrapPanel { HorizontalSpacing = 4, VerticalSpacing = 4 };
        for (var i = 0; i < row.Steps.Count; i++)
        {
            if (i > 0)
                steps.Children.Add(new TextBlock { Text = "›", FontSize = 11, Foreground = SubtleBrush, VerticalAlignment = VerticalAlignment.Center });
            var step = row.Steps[i];
            steps.Children.Add(new Border
            {
                Background = RowBg,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(7, 3, 7, 3),
                Child = new TextBlock
                {
                    Text = step.Text, FontSize = 11,
                    Foreground = step.Style switch { "ok" => OkBrush, "bad" => BadBrush, "warn" => WarnBrush, "run" => RunBrush, _ => MutedBrush }
                }
            });
        }
        body.Children.Add(steps);

        if (row.Details.Count > 0)
        {
            var grid = new Grid { ColumnSpacing = 12, RowSpacing = 4 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (var i = 0; i < row.Details.Count; i++)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var labelBlock = new TextBlock
                {
                    Text = row.Details[i].Label,
                    FontSize = 12,
                    Foreground = SubtleBrush
                };
                Grid.SetRow(labelBlock, i);
                Grid.SetColumn(labelBlock, 0);
                grid.Children.Add(labelBlock);

                var valueBlock = new TextBlock
                {
                    Text = row.Details[i].Value,
                    FontSize = 12,
                    Foreground = MutedBrush,
                    TextWrapping = TextWrapping.Wrap
                };
                Grid.SetRow(valueBlock, i);
                Grid.SetColumn(valueBlock, 1);
                grid.Children.Add(valueBlock);
            }
            body.Children.Add(grid);
        }

        foreach (var f in row.FailureLines)
            body.Children.Add(new TextBlock { Text = f, FontSize = 12, LineHeight = 19, Foreground = BadBrush, TextWrapping = TextWrapping.Wrap });

        var isCachedList = row.StateText == "缓存" || row.TraceLinks.Count > 1;
        if (isCachedList)
        {
            if (row.TraceLinks.Count > 0)
            {
                var linksPanel = new StackPanel { Spacing = 4 };
                foreach (var link in row.TraceLinks)
                    linksPanel.Children.Add(BuildTraceButton(link));
                body.Children.Add(linksPanel);
            }
        }
        else if (row.TraceLinks.Count > 0 || row.CanRetry)
        {
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            if (row.TraceLinks.Count == 1)
                buttons.Children.Add(BuildTraceButton(row.TraceLinks[0]));
            if (row.CanRetry)
            {
                var rawLabel = row.Label.TrimStart('#');
                var retryBtn = new Button
                {
                    Style = (Style)Application.Current.Resources["CgSmallButtonStyle"],
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Content = "重试此批"
                };
                retryBtn.Click += (_, _) => viewModel?.RetryBatch(rawLabel);
                buttons.Children.Add(retryBtn);
            }
            body.Children.Add(buttons);
        }
        return body;
    }

    private Button BuildTraceButton(TraceLink link)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        content.Children.Add(new IconView { Kind = "code", Size = 14 });
        content.Children.Add(new TextBlock { Text = link.Text, VerticalAlignment = VerticalAlignment.Center });
        var btn = new Button
        {
            Style = (Style)Application.Current.Resources["CgSmallButtonStyle"],
            HorizontalAlignment = HorizontalAlignment.Left,
            Content = content
        };
        btn.Click += (_, _) => TraceRequested?.Invoke(new TraceTarget(link.AttemptIds), btn);
        return btn;
    }

    private static (Brush Fg, Brush Bg) StateBrushes(string style) => style switch
    {
        "ok" => (OkBrush, OkBg),
        "run" => (RunBrush, RunBg),
        "bad" => (BadBrush, BadBg),
        "warn" => (WarnBrush, WarnBg),
        _ => (WaitBrush, WaitBg)
    };

    private static Border Chip(string text, Brush fg, Brush bg) => new()
    {
        Background = bg,
        CornerRadius = new CornerRadius(11),
        Height = 22,
        Padding = new Thickness(8, 0, 8, 0),
        VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock { Text = text, FontSize = 11, FontWeight = FontWeights.Bold, Foreground = fg, VerticalAlignment = VerticalAlignment.Center }
    };

    private void RenderQueue(IReadOnlyList<QueueRowItem> items)
    {
        if (items.Count == 0)
        {
            queueRows.Clear();
            QueueListHost.Children.Add(new TextBlock { Text = "当前没有后台翻译任务", FontSize = 13, Foreground = SubtleBrush });
            return;
        }
        queueRows.Show(items);
    }

    private static QueueRowView CreateQueueRow(QueueRowItem item)
    {
        var stack = new StackPanel { Spacing = 8 };
        var top = new Grid { ColumnSpacing = 10 };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        var trackLabel = new TextBlock
        {
            FontSize = 11, Foreground = SubtleBrush, MaxWidth = 132,
            VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
        };
        Grid.SetColumn(trackLabel, 1);
        top.Children.Add(title);
        top.Children.Add(trackLabel);
        var status = new TextBlock { FontSize = 13, Foreground = MutedBrush };
        Grid.SetColumn(status, 2);
        top.Children.Add(status);
        stack.Children.Add(top);
        var track = new Grid { Height = 4, CornerRadius = new CornerRadius(2), Background = WaitBg };
        var fill = new Border { Background = RunBrush, HorizontalAlignment = HorizontalAlignment.Left, Width = 0, CornerRadius = new CornerRadius(2) };
        track.Children.Add(fill);
        var view = new QueueRowView(stack, title, trackLabel, status, track, fill);
        track.SizeChanged += (_, _) => view.Layout();
        stack.Children.Add(track);
        return view;
    }

    private static void UpdateQueueRow(QueueRowView row, QueueRowItem item)
    {
        row.Title.Text = item.Title;
        row.TrackLabel.Text = item.TrackLabel;
        row.Status.Text = $"{item.StatusText} · {(int)Math.Round(item.Progress * 100)}%";
        // Progress only grows (UX-TRN-10): a refresh never redraws the bar from zero.
        row.Progress = Math.Max(row.Progress, item.Progress);
        row.Layout();
    }

    private sealed record QueueRowView(StackPanel Root, TextBlock Title, TextBlock TrackLabel, TextBlock Status, Grid Track, Border Fill)
    {
        public double Progress { get; set; }

        public void Layout() => Fill.Width = Track.ActualWidth * Math.Clamp(Progress, 0, 1);
    }

    private void RenderContext(TranslationPanelViewModel vm)
    {
        ContextSection.Visibility = vm.ContextStatus is null ? Visibility.Collapsed : Visibility.Visible;
        var count = vm.ContextRecord?.Glossary.Count ?? 0;
        ContextStatus.Text = vm.ContextStatus == "已生成" && count > 0 ? $"已生成 · {count} 项" : vm.ContextStatus ?? "";
        var (fg, bg) = StateBrushes(vm.ContextStatus switch { "已生成" => "ok", "生成中" => "run", "失败，已跳过" => "bad", _ => "wait" });
        ContextStatus.Foreground = fg;
        ContextChip.Background = bg;
        ContextSources.Text = vm.ContextSourcesText ?? "";
        ContextContent.Visibility = contextExpanded && vm.ContextRecord is not null ? Visibility.Visible : Visibility.Collapsed;
        ContextTraceButton.Visibility = vm.ContextTraceId.HasValue ? Visibility.Visible : Visibility.Collapsed;
        if (ReferenceEquals(renderedContext, vm.ContextRecord))
            return;

        renderedContext = vm.ContextRecord;
        ResetSpoiler();
        GlossaryChips.Children.Clear();
        if (renderedContext is not { Glossary.Count: > 0 } context)
            return;

        foreach (var entry in context.Glossary.Take(6))
        {
            var text = new TextBlock { FontSize = 12 };
            text.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = entry.Source + " ", Foreground = SubtleBrush });
            text.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = entry.Target });
            GlossaryChips.Children.Add(new Border { Background = RowBg, CornerRadius = new CornerRadius(8), Padding = new Thickness(9, 4, 9, 4), Child = text });
        }
        if (context.Glossary.Count > 6)
            GlossaryChips.Children.Add(new TextBlock
            {
                Text = $"还有 {context.Glossary.Count - 6} 项", FontSize = 12, Foreground = SubtleBrush, VerticalAlignment = VerticalAlignment.Center
            });
    }

    private void OnContextToggleClick(object sender, RoutedEventArgs e)
    {
        SetContextExpanded(!contextExpanded);
        if (viewModel is not null)
        {
            if (contextExpanded)
                viewModel.RefreshContextTrace();
            RenderContext(viewModel);
        }
    }

    private void OnContextTraceClick(object sender, RoutedEventArgs e)
    {
        if (viewModel?.ContextTraceId is { } id)
            TraceRequested?.Invoke(new TraceTarget([id]), (UIElement)sender);
    }

    private void SetContextExpanded(bool expanded)
    {
        contextExpanded = expanded;
        ContextChevronRotate.Angle = expanded ? 90 : 0;
    }

    private void ResetSpoiler() => RenderSpoiler(revealed: false);

    private void OnBackgroundToggle(object sender, RoutedEventArgs e) => RenderSpoiler(!spoilerRevealed);

    /// <summary>The plot background may spoil the show, so it stays hidden until clicked (UX-TRN-07).</summary>
    private void RenderSpoiler(bool revealed)
    {
        spoilerRevealed = revealed;
        var background = renderedContext?.Background;
        BackgroundToggle.Visibility = string.IsNullOrWhiteSpace(background) ? Visibility.Collapsed : Visibility.Visible;
        BackgroundText.Text = revealed ? background ?? "" : "剧情背景（可能剧透，点击显示）";
        BackgroundText.Foreground = revealed ? MutedBrush : SubtleBrush;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(BackgroundToggle, revealed ? "隐藏剧情背景" : "剧情背景（可能剧透，点击显示）");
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
                    Background = Palette.Brush("CgOverlayBrush"),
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
        if (ReferenceEquals(viewModel, vm) && vm.Start(request, searchDecision) is { } hint)
            ToastRequested?.Invoke(hint);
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

    private void OnFilterChanged(object? sender, int index)
    {
        if (viewModel is null)
            return;
        viewModel.Filter = index switch
        {
            1 => BatchFilter.Active,
            2 => BatchFilter.Failed,
            3 => BatchFilter.Done,
            _ => BatchFilter.All
        };
    }
}
