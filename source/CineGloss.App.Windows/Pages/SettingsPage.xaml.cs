using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Presentation.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CineGloss.App.Windows.Pages;

public sealed partial class SettingsPage : Page
{
    private readonly SettingsViewModel viewModel;

    public SettingsPage()
    {
        viewModel = ((App)Application.Current).Services.Provider.GetRequiredService<SettingsViewModel>();
        InitializeComponent();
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
        MarkKaoyanToggle.IsOn = viewModel.MarkKaoyan;
        MarkCet6Toggle.IsOn = viewModel.MarkCet6;
        AutoPauseToggle.IsOn = viewModel.LookupAutoPause;
    }

    private void OnPlaybackNavClick(object sender, RoutedEventArgs e) => PlaybackSection.StartBringIntoView();
    private void OnSubtitleNavClick(object sender, RoutedEventArgs e) => SubtitleSection.StartBringIntoView();
    private void OnLookupNavClick(object sender, RoutedEventArgs e) => LookupSection.StartBringIntoView();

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

    private void OnMarkKaoyanChanged(object sender, RoutedEventArgs e) =>
        viewModel.MarkKaoyan = ((ToggleSwitch)sender).IsOn;

    private void OnMarkCet6Changed(object sender, RoutedEventArgs e) =>
        viewModel.MarkCet6 = ((ToggleSwitch)sender).IsOn;

    private void OnAutoPauseChanged(object sender, RoutedEventArgs e) =>
        viewModel.LookupAutoPause = ((ToggleSwitch)sender).IsOn;
}
