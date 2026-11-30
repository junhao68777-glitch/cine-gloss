using CineGloss.App.Windows.Themes;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Core.Translation;
using CineGloss.Presentation.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CineGloss.App.Windows.Pages;

public sealed partial class SettingsPage : Page
{
    private readonly SettingsViewModel viewModel;
    private readonly TranslationSettingsViewModel translation;
    private bool syncingTranslation;
    private CancellationTokenSource? testCts;

    public SettingsPage()
    {
        var services = ((App)Application.Current).Services.Provider;
        viewModel = services.GetRequiredService<SettingsViewModel>();
        translation = services.GetRequiredService<TranslationSettingsViewModel>();
        InitializeComponent();
        RenderGamepadKeyTable();
        ActualThemeChanged += (_, _) => RenderGamepadKeyTable();

        DevicePicker.ItemsSource = viewModel.AudioDevices;
        DevicePicker.SelectedItem = viewModel.AudioDevices.FirstOrDefault(device => device.Name == viewModel.SelectedAudioDevice);
        Passthrough.IsOn = viewModel.AudioPassthrough;
        foreach (var percent in viewModel.WatchedThresholdOptions)
        {
            var option = new ComboBoxItem { Tag = percent, Content = FormattableString.Invariant($"最后 {percent}%") };
            Threshold.Items.Add(option);
            if (percent == viewModel.WatchedThresholdPercent)
                Threshold.SelectedItem = option;
        }

        OriginalSizePicker.ItemsSource = viewModel.TextSizeOptions;
        OriginalSizePicker.SelectedItem = viewModel.TextSizeOptions.FirstOrDefault(o => o.Value == viewModel.OriginalSubtitleSize);
        TranslationSizePicker.ItemsSource = viewModel.TextSizeOptions;
        TranslationSizePicker.SelectedItem = viewModel.TextSizeOptions.FirstOrDefault(o => o.Value == viewModel.TranslationSubtitleSize);
        BottomOffsetPicker.ItemsSource = viewModel.BottomOffsetOptions;
        BottomOffsetPicker.SelectedItem = viewModel.BottomOffsetOptions.FirstOrDefault(o => o.Value == viewModel.SubtitleBottomOffset);
        RevealOnPauseToggle.IsOn = viewModel.ShowTranslationOnManualPause;
        OriginalModeTranslationPicker.ItemsSource = viewModel.OriginalModeTranslationOptions;
        OriginalModeTranslationPicker.SelectedItem = viewModel.OriginalModeTranslationOptions.First(o => o.Value == viewModel.OriginalModeTranslation);
        ShowCueStripToggle.IsOn = viewModel.ShowCueStrip;
        CueStripPlacementPicker.ItemsSource = viewModel.CueStripPlacementOptions;
        CueStripPlacementPicker.SelectedItem = viewModel.CueStripPlacementOptions.First(o => o.Value == viewModel.CueStripPlacement);
        CueStripPlacementPicker.IsEnabled = viewModel.ShowCueStrip;
        MarkKaoyanToggle.IsOn = viewModel.MarkKaoyan;
        MarkCet6Toggle.IsOn = viewModel.MarkCet6;
        AutoPauseToggle.IsOn = viewModel.LookupAutoPause;
        CursorSpeedPicker.ItemsSource = viewModel.CursorSpeedOptions;
        CursorSpeedPicker.SelectedItem = viewModel.CursorSpeedOptions.First(o => o.Value == viewModel.CursorSpeed);

        ProviderPicker.ItemsSource = translation.ProviderOptions;
        SyncTranslationUi();
        ModelBox.Loaded += (_, _) =>
        {
            syncingTranslation = true;
            try
            {
                if (translation.ModelSuggestions.Contains(translation.Model, StringComparer.Ordinal))
                    ModelBox.SelectedItem = translation.Model;
                ModelBox.Text = translation.Model;
            }
            finally
            {
                syncingTranslation = false;
            }
        };
        Unloaded += OnUnloaded;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        testCts?.Cancel();
        testCts?.Dispose();
        testCts = null;
    }

    private void SyncTranslationUi()
    {
        syncingTranslation = true;
        try
        {
            ProviderPicker.SelectedItem = translation.ProviderOptions.FirstOrDefault(o => o.Value == translation.Provider);
            WebSearchToggle.IsEnabled = translation.Provider == ChatProvider.DeepSeek;
            WebSearchToggle.IsOn = WebSearchToggle.IsEnabled && translation.WebSearch;
            BaseUrlBox.Text = translation.BaseUrl;
            UpdateBaseUrlError();
            KeyStatusText.Text = translation.KeyStatusText;
            ClearKeyButton.IsEnabled = translation.HasKey;

            ModelBox.ItemsSource = translation.ModelSuggestions;
            ModelBox.SelectedItem = translation.ModelSuggestions.Contains(translation.Model, StringComparer.Ordinal)
                ? translation.Model
                : null;
            ModelBox.Text = translation.Model;

            ContextTokensBox.Value = translation.ContextTokens;
            MaxOutputTokensBox.Maximum = translation.ContextTokens;
            MaxOutputTokensBox.Value = translation.MaxOutputTokens;

            var efforts = translation.EffortOptions;
            EffortPicker.ItemsSource = efforts;
            EffortPicker.SelectedItem = efforts.FirstOrDefault(o => o.Value == translation.ReasoningEffort) ?? efforts[0];

            FirstBatchSizeBox.Value = translation.FirstBatchSize;
            BatchSizeBox.Value = translation.BatchSize;
            ContextCuesBox.Value = translation.ContextCues;

            TestConnectionButton.IsEnabled = !translation.IsTesting;
            ConnectionResultText.Text = translation.ConnectionResultText ?? string.Empty;
        }
        finally
        {
            syncingTranslation = false;
        }
    }

    private void UpdateBaseUrlError()
    {
        var err = translation.BaseUrlError;
        BaseUrlErrorText.Text = err ?? string.Empty;
        BaseUrlErrorText.Visibility = string.IsNullOrEmpty(err) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnAppearanceNavClick(object sender, RoutedEventArgs e) => AppearanceSection.StartBringIntoView();
    private void OnLibraryNavClick(object sender, RoutedEventArgs e) => LibrarySection.StartBringIntoView();
    private void OnPlaybackNavClick(object sender, RoutedEventArgs e) => PlaybackSection.StartBringIntoView();
    private void OnSubtitleNavClick(object sender, RoutedEventArgs e) => SubtitleSection.StartBringIntoView();
    private void OnLookupNavClick(object sender, RoutedEventArgs e) => LookupSection.StartBringIntoView();
    private void OnTranslationNavClick(object sender, RoutedEventArgs e) => TranslationSection.StartBringIntoView();
    private void OnGamepadNavClick(object sender, RoutedEventArgs e) => GamepadSection.StartBringIntoView();
    private void OnCacheNavClick(object sender, RoutedEventArgs e) => CacheSection.StartBringIntoView();
    private void OnAboutNavClick(object sender, RoutedEventArgs e) => AboutSection.StartBringIntoView();

    private void RenderGamepadKeyTable()
    {
        GamepadKeySections.Children.Clear();
        var secondary = BrowseBrushes.Get(this, "BrowseTextSecondaryBrush");
        var background = BrowseBrushes.Get(this, "BrowseCardBrush");
        foreach (var section in GamepadKeyTable.Sections)
        {
            var rows = new StackPanel { Background = background, CornerRadius = new CornerRadius(8), Padding = new Thickness(16, 12, 16, 12), Spacing = 8 };
            rows.Children.Add(new TextBlock { Text = section.Title, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            if (section.Note is { } note)
                rows.Children.Add(new TextBlock { Text = note, Foreground = secondary, TextWrapping = TextWrapping.Wrap });

            foreach (var row in section.Rows)
            {
                var grid = new Grid { ColumnSpacing = 12 };
                grid.ColumnDefinitions.Add(new() { Width = new GridLength(132) });
                grid.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
                var action = new TextBlock { Text = row.Action, TextWrapping = TextWrapping.Wrap };
                Grid.SetColumn(action, 1);
                grid.Children.Add(new TextBlock { Text = row.Keys, TextWrapping = TextWrapping.Wrap });
                grid.Children.Add(action);
                rows.Children.Add(grid);
            }

            GamepadKeySections.Children.Add(rows);
        }
    }

    private void OnDeviceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DevicePicker.SelectedItem is AudioDevice device)
            viewModel.SelectedAudioDevice = device.Name;
    }

    private void OnPassthroughChanged(object sender, RoutedEventArgs e) =>
        viewModel.AudioPassthrough = ((ToggleSwitch)sender).IsOn;

    private void OnThresholdChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Threshold.SelectedItem is ComboBoxItem { Tag: int percent })
            viewModel.WatchedThresholdPercent = percent;
    }

    private void OnOriginalSizeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (OriginalSizePicker.SelectedItem is SettingOption<SubtitleTextSize> option)
            viewModel.OriginalSubtitleSize = option.Value;
    }

    private void OnTranslationSizeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TranslationSizePicker.SelectedItem is SettingOption<SubtitleTextSize> option)
            viewModel.TranslationSubtitleSize = option.Value;
    }

    private void OnBottomOffsetChanged(object sender, SelectionChangedEventArgs e)
    {
        if (BottomOffsetPicker.SelectedItem is SettingOption<SubtitleBottomOffset> option)
            viewModel.SubtitleBottomOffset = option.Value;
    }

    private void OnRevealOnPauseChanged(object sender, RoutedEventArgs e) =>
        viewModel.ShowTranslationOnManualPause = ((ToggleSwitch)sender).IsOn;

    private void OnOriginalModeTranslationChanged(object sender, SelectionChangedEventArgs e)
    {
        if (OriginalModeTranslationPicker.SelectedItem is SettingOption<OriginalModeTranslation> option)
            viewModel.OriginalModeTranslation = option.Value;
    }

    private void OnShowCueStripChanged(object sender, RoutedEventArgs e)
    {
        viewModel.ShowCueStrip = ((ToggleSwitch)sender).IsOn;
        CueStripPlacementPicker.IsEnabled = viewModel.ShowCueStrip;
    }

    private void OnCueStripPlacementChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CueStripPlacementPicker.SelectedItem is SettingOption<CueStripPlacement> option)
            viewModel.CueStripPlacement = option.Value;
    }

    private void OnMarkKaoyanChanged(object sender, RoutedEventArgs e) =>
        viewModel.MarkKaoyan = ((ToggleSwitch)sender).IsOn;

    private void OnMarkCet6Changed(object sender, RoutedEventArgs e) =>
        viewModel.MarkCet6 = ((ToggleSwitch)sender).IsOn;

    private void OnAutoPauseChanged(object sender, RoutedEventArgs e) =>
        viewModel.LookupAutoPause = ((ToggleSwitch)sender).IsOn;

    private void OnCursorSpeedChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CursorSpeedPicker.SelectedItem is SettingOption<GamepadCursorSpeed> option)
            viewModel.CursorSpeed = option.Value;
    }

    private void OnProviderChanged(object sender, SelectionChangedEventArgs e)
    {
        if (syncingTranslation)
            return;
        if (ProviderPicker.SelectedItem is SettingOption<ChatProvider> option)
        {
            translation.Provider = option.Value;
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
        KeyStatusText.Text = translation.KeyStatusText;
        ClearKeyButton.IsEnabled = translation.HasKey;
    }

    private void OnClearKeyClick(object sender, RoutedEventArgs e)
    {
        translation.ClearKey();
        KeyStatusText.Text = translation.KeyStatusText;
        ClearKeyButton.IsEnabled = translation.HasKey;
    }

    private void OnModelSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (syncingTranslation)
            return;
        if (ModelBox.SelectedItem is string model)
            translation.Model = model;
    }

    private void OnModelLostFocus(object sender, RoutedEventArgs e)
    {
        if (syncingTranslation)
            return;
        translation.Model = ModelBox.Text;
    }

    private void OnModelTextSubmitted(ComboBox sender, ComboBoxTextSubmittedEventArgs args)
    {
        if (syncingTranslation)
            return;
        translation.Model = args.Text;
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

    private void OnEffortChanged(object sender, SelectionChangedEventArgs e)
    {
        if (syncingTranslation)
            return;
        if (EffortPicker.SelectedItem is SettingOption<string?> option)
            translation.ReasoningEffort = option.Value;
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
        ConnectionResultText.Text = "正在测试连接…";
        try
        {
            await translation.TestConnectionAsync(testCts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        TestConnectionButton.IsEnabled = !translation.IsTesting;
        ConnectionResultText.Text = translation.ConnectionResultText ?? string.Empty;
    }
}
