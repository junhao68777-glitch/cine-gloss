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
        foreach (var percent in viewModel.WatchedThresholdOptions)
        {
            var option = new ComboBoxItem { Tag = percent, Content = FormattableString.Invariant($"最后 {percent}%") };
            Threshold.Items.Add(option);
            if (percent == viewModel.WatchedThresholdPercent)
                Threshold.SelectedItem = option;
        }
    }

    private void OnThresholdChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Threshold.SelectedItem is ComboBoxItem { Tag: int percent })
            viewModel.WatchedThresholdPercent = percent;
    }
}
