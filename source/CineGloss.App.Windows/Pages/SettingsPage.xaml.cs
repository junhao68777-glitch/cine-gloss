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
}
