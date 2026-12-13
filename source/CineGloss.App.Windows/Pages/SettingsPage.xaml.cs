using System.Diagnostics;
using CineGloss.App.Windows.Controls;
using CineGloss.App.Windows.Themes;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Core.Translation;
using CineGloss.Presentation.Player.Translation;
using CineGloss.Presentation.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace CineGloss.App.Windows.Pages;

public sealed partial class SettingsPage : Page
{
    private readonly SettingsViewModel viewModel;
    private readonly TranslationSettingsViewModel translation;
    private static int lastGroup;
    private readonly List<Button> groupButtons;
    private readonly SlidingIndicator groupIndicator;
    private bool syncingTranslation;
    private TranslationModelChoice? modelChoice;
    private CancellationTokenSource? testCts;

    public SettingsPage()
    {
        var services = ((App)Application.Current).Services.Provider;
        viewModel = services.GetRequiredService<SettingsViewModel>();
        translation = services.GetRequiredService<TranslationSettingsViewModel>();
        InitializeComponent();
        groupButtons = Groups.Children.OfType<Button>().ToList();
        groupIndicator = new SlidingIndicator(GroupPill, GroupLayer);
        foreach (var button in groupButtons)
        {
            // UX-VIS-21: each group icon plays its motion once on hover or focus.
            var icon = ((Panel)button.Content).Children.OfType<IconView>().First();
            button.PointerEntered += (_, _) => icon.PlayEnter();
            button.GotFocus += (_, _) => icon.PlayEnter();
            button.PointerExited += (_, _) => icon.PlayLeave();
            button.LostFocus += (_, _) => icon.PlayLeave();
        }
        ShowGroup(lastGroup, animate: false);

        KeysTabs.Items = ["手柄", "键盘"];
        KeysTabs.SelectedIndex = 0;
        KeysTabs.SelectionChanged += (_, index) =>
        {
            GamepadTab.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
            KeyboardTab.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
        };
        RenderOtherKeys();
        RenderKeyboardList();
        EffortSwitch.SelectionChanged += OnEffortChanged;

        DevicePicker.Items = viewModel.AudioDevices.Select(device => new DropdownItem(device.Description, Value: device)).ToArray();
        DevicePicker.SelectedIndex = viewModel.AudioDevices.ToList().FindIndex(device => device.Name == viewModel.SelectedAudioDevice);
        Passthrough.IsOn = viewModel.AudioPassthrough;
        Threshold.Items = viewModel.WatchedThresholdOptions
            .Select(percent => new DropdownItem(FormattableString.Invariant($"最后 {percent}%"), Value: percent)).ToArray();
        Threshold.SelectedIndex = viewModel.WatchedThresholdOptions.ToList().IndexOf(viewModel.WatchedThresholdPercent);

        SetOptions(OriginalSizePicker, viewModel.TextSizeOptions, viewModel.OriginalSubtitleSize);
        SetOptions(TranslationSizePicker, viewModel.TextSizeOptions, viewModel.TranslationSubtitleSize);
        SetOptions(BottomOffsetPicker, viewModel.BottomOffsetOptions, viewModel.SubtitleBottomOffset);
        RevealOnPauseToggle.IsOn = viewModel.ShowTranslationOnManualPause;
        SetOptions(OriginalModeTranslationPicker, viewModel.OriginalModeTranslationOptions, viewModel.OriginalModeTranslation);
        ShowCueStripToggle.IsOn = viewModel.ShowCueStrip;
        SetOptions(CueStripPlacementPicker, viewModel.CueStripPlacementOptions, viewModel.CueStripPlacement);
        CueStripPlacementPicker.IsEnabled = viewModel.ShowCueStrip;
        MarkKaoyanToggle.IsOn = viewModel.MarkKaoyan;
        MarkCet6Toggle.IsOn = viewModel.MarkCet6;
        AutoPauseToggle.IsOn = viewModel.LookupAutoPause;
        SetOptions(CursorSpeedPicker, viewModel.CursorSpeedOptions, viewModel.CursorSpeed);

        SyncTranslationUi();
        Unloaded += OnUnloaded;
    }

    private static void SetOptions<T>(DropdownBox dropdown, IReadOnlyList<SettingOption<T>> options, T selected)
    {
        dropdown.Items = options.Select(option => new DropdownItem(option.Label, Value: option.Value)).ToArray();
        dropdown.SelectedIndex = options.ToList().FindIndex(option => EqualityComparer<T>.Default.Equals(option.Value, selected));
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (modelChoice is not null)
        {
            modelChoice.PropertyChanged -= OnModelChoiceChanged;
            modelChoice.Dispose();
            modelChoice = null;
        }
        testCts?.Cancel();
        testCts?.Dispose();
        testCts = null;
    }

    private void SyncTranslationUi()
    {
        syncingTranslation = true;
        try
        {
            SetOptions(ProviderPicker, translation.ProviderOptions, translation.Provider);
            WebSearchToggle.IsEnabled = translation.Provider == ChatProvider.DeepSeek;
            WebSearchToggle.IsOn = WebSearchToggle.IsEnabled && translation.WebSearch;
            TraceSizeText.Text = translation.TraceSizeText;
            BaseUrlBox.Text = translation.BaseUrl;
            UpdateBaseUrlError();
            UpdateKeyStatus();

            SyncModelDropdown();

            ContextTokensBox.Value = translation.ContextTokens;
            MaxOutputTokensBox.Maximum = translation.ContextTokens;
            MaxOutputTokensBox.Value = translation.MaxOutputTokens;

            var efforts = translation.EffortOptions;
            EffortSwitch.Items = efforts.Select(o => o.Label).ToArray();
            EffortSwitch.SelectedIndex = Math.Max(0, efforts.ToList().FindIndex(o => o.Value == translation.ReasoningEffort));

            FirstBatchSizeBox.Value = translation.FirstBatchSize;
            BatchSizeBox.Value = translation.BatchSize;
            ContextCuesBox.Value = translation.ContextCues;

            TestConnectionButton.IsEnabled = !translation.IsTesting;
            ShowConnectionResult(translation.ConnectionResultText);
        }
        finally
        {
            syncingTranslation = false;
        }
    }

    private void SyncModelDropdown()
    {
        var options = modelChoice?.ModelOptions ?? translation.ModelSuggestions;
        var models = options.Prepend(translation.Model)
            .Where(model => !string.IsNullOrWhiteSpace(model)).Distinct(StringComparer.Ordinal).ToList();
        ModelBox.Items = models.Select(model => new DropdownItem(model, Value: model)).ToArray();
        ModelBox.SelectedIndex = models.IndexOf(translation.Model);
        ModelBox.PlaceholderText = translation.Model;
        ModelBox.MenuNote = modelChoice?.ModelMenuNote;
    }

    private async void OnModelOpening(object? sender, EventArgs e)
    {
        if (modelChoice is null)
        {
            var services = ((App)Application.Current).Services.Provider;
            modelChoice = ActivatorUtilities.CreateInstance<TranslationModelChoice>(services);
            modelChoice.PropertyChanged += OnModelChoiceChanged;
        }
        await modelChoice.LoadModelsAsync(CancellationToken.None);
    }

    private void OnModelChoiceChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TranslationModelChoice.ModelOptions) or nameof(TranslationModelChoice.ModelMenuNote))
            SyncModelDropdown();
    }

    private void UpdateBaseUrlError()
    {
        BaseUrlRow.Hint = translation.BaseUrlError;
        BaseUrlRow.HintIsError = !string.IsNullOrEmpty(translation.BaseUrlError);
    }

    private void UpdateKeyStatus()
    {
        ApiKeyRow.Hint = $"{translation.KeyStatusText} · 保存在 Windows 凭据管理器，不写进设置文件";
        ClearKeyButton.IsEnabled = translation.HasKey;
    }

    private void ShowConnectionResult(string? result) =>
        ConnectionRow.Hint = string.IsNullOrEmpty(result) ? "发一条很短的请求检查是否可用" : result;

    private void OnGroupClick(object sender, RoutedEventArgs e) => ShowGroup(groupButtons.IndexOf((Button)sender), animate: true);

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is true)
            ShowGroup(groupButtons.FindIndex(button => Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(button) == "媒体库"), animate: false);
    }

    /// <summary>Shows one group on the right (UX-SET layout); the pill slides to its button (UX-VIS-20).</summary>
    private void ShowGroup(int index, bool animate)
    {
        if (index < 0 || index >= groupButtons.Count)
            index = 0;
        lastGroup = index;
        for (var i = 0; i < Bodies.Children.Count; i++)
            Bodies.Children[i].Visibility = i == index ? Visibility.Visible : Visibility.Collapsed;
        for (var i = 0; i < groupButtons.Count; i++)
            groupButtons[i].Foreground = Palette.Brush(i == index ? "CgTextBrush" : "CgSubBrush");
        groupIndicator.MoveTo(groupButtons[index], animate);
        TraceSizeText.Text = translation.TraceSizeText;
        BodyScroll.ChangeView(null, 0, null, disableAnimation: true);
    }

    private void OnOpenTraceFolderClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(translation.TraceDirectory);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{translation.TraceDirectory}\"") { UseShellExecute = false });
        }
        catch
        {
            // Ignore shell launch failures.
        }
    }

    /// <summary>Every group fills the column up to 760px (plus the right gutter), however short its rows are.</summary>
    private void OnBodySizeChanged(object sender, SizeChangedEventArgs e) =>
        Bodies.Width = Math.Max(0, Math.Min(816, e.NewSize.Width));

    private void OnBatchHeaderClick(object sender, RoutedEventArgs e) => Toggle(BatchList, BatchChevron);

    private void OnOtherKeysClick(object sender, RoutedEventArgs e) => Toggle(OtherKeysGrid, OtherKeysChevron);

    private static void Toggle(FrameworkElement body, FontIcon chevron)
    {
        var open = body.Visibility != Visibility.Visible;
        body.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        var rotate = (RotateTransform)chevron.RenderTransform;
        if (Motion.IsReduced)
        {
            rotate.Angle = open ? 90 : 0;
            return;
        }
        var animation = new DoubleAnimation
        {
            To = open ? 90 : 0,
            Duration = TimeSpan.FromMilliseconds(250),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(animation, rotate);
        Storyboard.SetTargetProperty(animation, "Angle");
        var board = new Storyboard();
        board.Children.Add(animation);
        board.Begin();
    }

    /// <summary>UX-KEY-10: the fixed keys of the menu state, the side panel and the browse pages, in three columns.</summary>
    private void RenderOtherKeys()
    {
        var sections = GamepadKeyTable.Sections.Skip(1).ToList();
        for (var i = 0; i < sections.Count; i++)
        {
            OtherKeysGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var column = new StackPanel { Spacing = 6 };
            column.Children.Add(new TextBlock
            {
                Text = sections[i].Title,
                FontSize = 12,
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                Foreground = Palette.Brush("CgFaintBrush"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 6, 0, 2)
            });
            foreach (var row in sections[i].Rows)
            {
                var line = new Grid { ColumnSpacing = 8 };
                line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
                line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                line.Children.Add(new TextBlock
                {
                    Text = row.Keys,
                    FontSize = 12.5,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap
                });
                var action = new TextBlock { Text = row.Action, FontSize = 12.5, Foreground = Palette.Brush("CgSubBrush"), TextWrapping = TextWrapping.Wrap };
                Grid.SetColumn(action, 1);
                line.Children.Add(action);
                column.Children.Add(line);
            }
            Grid.SetColumn(column, i);
            OtherKeysGrid.Children.Add(column);
        }
    }

    /// <summary>UX-KEY-11: two columns of shortcuts with their key chips; fixed ones carry a lock.</summary>
    private void RenderKeyboardList()
    {
        var rows = KeyMapText.KeyboardRows;
        for (var i = 0; i < (rows.Count + 1) / 2; i++)
            KeyboardList.RowDefinitions.Add(new RowDefinition { Height = new GridLength(40) });
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var locked = row.LockReason is not null;
            var line = new Grid { Padding = new Thickness(12, 0, 12, 0), ColumnSpacing = 10 };
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line.Children.Add(new TextBlock
            {
                Text = row.Action,
                FontSize = 13.5,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = Palette.Brush(locked ? "CgFaintBrush" : "CgTextBrush")
            });
            if (locked)
            {
                var lockIcon = new IconView { Kind = "lock", Size = 13, Foreground = Palette.Brush("CgFaintBrush"), VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(lockIcon, 1);
                line.Children.Add(lockIcon);
                ToolTipService.SetToolTip(line, row.LockReason);
            }
            var chip = new Border
            {
                MinWidth = 28,
                Height = 24,
                Padding = new Thickness(8, 0, 8, 0),
                CornerRadius = new CornerRadius(7),
                Background = Palette.Brush("CgFill2Brush"),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = row.Keys,
                    FontSize = 12,
                    FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            Grid.SetColumn(chip, 2);
            line.Children.Add(chip);
            Grid.SetRow(line, i / 2);
            Grid.SetColumn(line, i % 2);
            KeyboardList.Children.Add(line);
        }
    }

    private void OnDeviceChanged(object? sender, EventArgs e)
    {
        if (DevicePicker.SelectedItem?.Value is AudioDevice device)
            viewModel.SelectedAudioDevice = device.Name;
    }

    private void OnPassthroughChanged(object sender, RoutedEventArgs e) =>
        viewModel.AudioPassthrough = ((ToggleSwitch)sender).IsOn;

    private void OnThresholdChanged(object? sender, EventArgs e)
    {
        if (Threshold.SelectedItem?.Value is int percent)
            viewModel.WatchedThresholdPercent = percent;
    }

    private void OnOriginalSizeChanged(object? sender, EventArgs e)
    {
        if (OriginalSizePicker.SelectedItem?.Value is SubtitleTextSize size)
            viewModel.OriginalSubtitleSize = size;
    }

    private void OnTranslationSizeChanged(object? sender, EventArgs e)
    {
        if (TranslationSizePicker.SelectedItem?.Value is SubtitleTextSize size)
            viewModel.TranslationSubtitleSize = size;
    }

    private void OnBottomOffsetChanged(object? sender, EventArgs e)
    {
        if (BottomOffsetPicker.SelectedItem?.Value is SubtitleBottomOffset offset)
            viewModel.SubtitleBottomOffset = offset;
    }

    private void OnRevealOnPauseChanged(object sender, RoutedEventArgs e) =>
        viewModel.ShowTranslationOnManualPause = ((ToggleSwitch)sender).IsOn;

    private void OnOriginalModeTranslationChanged(object? sender, EventArgs e)
    {
        if (OriginalModeTranslationPicker.SelectedItem?.Value is OriginalModeTranslation mode)
            viewModel.OriginalModeTranslation = mode;
    }

    private void OnShowCueStripChanged(object sender, RoutedEventArgs e)
    {
        viewModel.ShowCueStrip = ((ToggleSwitch)sender).IsOn;
        CueStripPlacementPicker.IsEnabled = viewModel.ShowCueStrip;
    }

    private void OnCueStripPlacementChanged(object? sender, EventArgs e)
    {
        if (CueStripPlacementPicker.SelectedItem?.Value is CueStripPlacement placement)
            viewModel.CueStripPlacement = placement;
    }

    private void OnMarkKaoyanChanged(object sender, RoutedEventArgs e) =>
        viewModel.MarkKaoyan = ((ToggleSwitch)sender).IsOn;

    private void OnMarkCet6Changed(object sender, RoutedEventArgs e) =>
        viewModel.MarkCet6 = ((ToggleSwitch)sender).IsOn;

    private void OnAutoPauseChanged(object sender, RoutedEventArgs e) =>
        viewModel.LookupAutoPause = ((ToggleSwitch)sender).IsOn;

    private void OnCursorSpeedChanged(object? sender, EventArgs e)
    {
        if (CursorSpeedPicker.SelectedItem?.Value is GamepadCursorSpeed speed)
            viewModel.CursorSpeed = speed;
    }

    private void OnProviderChanged(object? sender, EventArgs e)
    {
        if (syncingTranslation)
            return;
        if (ProviderPicker.SelectedItem?.Value is ChatProvider provider)
        {
            translation.Provider = provider;
            SyncTranslationUi();
        }
    }

    private void OnWebSearchToggled(object sender, RoutedEventArgs e)
    {
        if (!syncingTranslation)
            translation.WebSearch = WebSearchToggle.IsOn;
    }

    private void OnBaseUrlLostFocus(object sender, RoutedEventArgs e)
    {
        if (syncingTranslation)
            return;
        translation.CommitBaseUrl(BaseUrlBox.Text);
        UpdateBaseUrlError();
    }

    private void OnSaveKeyClick(object sender, RoutedEventArgs e)
    {
        translation.SaveKey(ApiKeyBox.Password);
        ApiKeyBox.Password = string.Empty;
        UpdateKeyStatus();
    }

    private void OnClearKeyClick(object sender, RoutedEventArgs e)
    {
        translation.ClearKey();
        UpdateKeyStatus();
    }

    private void OnModelSelectionChanged(object? sender, EventArgs e)
    {
        if (syncingTranslation)
            return;
        if (ModelBox.SelectedItem?.Value is string model)
            translation.Model = model;
    }

    private void OnModelTextSubmitted(object? sender, string text)
    {
        if (syncingTranslation)
            return;
        translation.Model = text;
        SyncModelDropdown();
    }

    private void OnContextTokensChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (syncingTranslation || double.IsNaN(args.NewValue))
            return;
        translation.ContextTokens = (int)Math.Round(args.NewValue);
        SyncTranslationUi();
    }

    private void OnMaxOutputTokensChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (syncingTranslation || double.IsNaN(args.NewValue))
            return;
        translation.MaxOutputTokens = (int)Math.Round(args.NewValue);
        SyncTranslationUi();
    }

    private void OnEffortChanged(object? sender, int index)
    {
        var efforts = translation.EffortOptions;
        if (!syncingTranslation && index >= 0 && index < efforts.Count)
            translation.ReasoningEffort = efforts[index].Value;
    }

    private void OnFirstBatchSizeChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (syncingTranslation || double.IsNaN(args.NewValue))
            return;
        translation.FirstBatchSize = (int)Math.Round(args.NewValue);
    }

    private void OnBatchSizeChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (syncingTranslation || double.IsNaN(args.NewValue))
            return;
        translation.BatchSize = (int)Math.Round(args.NewValue);
    }

    private void OnContextCuesChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (syncingTranslation || double.IsNaN(args.NewValue))
            return;
        translation.ContextCues = (int)Math.Round(args.NewValue);
    }

    private async void OnTestConnectionClick(object sender, RoutedEventArgs e)
    {
        testCts?.Cancel();
        testCts?.Dispose();
        testCts = new CancellationTokenSource();
        TestConnectionButton.IsEnabled = false;
        ShowConnectionResult("正在测试连接…");
        try
        {
            await translation.TestConnectionAsync(testCts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        TestConnectionButton.IsEnabled = !translation.IsTesting;
        ShowConnectionResult(translation.ConnectionResultText);
    }
}
