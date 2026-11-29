using CineGloss.Core.Abstractions;
using CineGloss.Presentation.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CineGloss.App.Windows.Controls;

public sealed partial class AppearanceSettingsPanel : UserControl
{
    private readonly SettingsViewModel viewModel;
    private bool syncing;

    public AppearanceSettingsPanel()
    {
        var services = ((App)Application.Current).Services.Provider;
        viewModel = services.GetRequiredService<SettingsViewModel>();
        InitializeComponent();
        syncing = true;
        try
        {
            ThemePicker.ItemsSource = viewModel.ThemeOptions;
            ThemePicker.SelectedItem = viewModel.ThemeOptions.FirstOrDefault(o => o.Value == viewModel.Theme) ?? viewModel.ThemeOptions[0];
            ReduceMotionToggle.IsOn = viewModel.ReduceMotion;
        }
        finally
        {
            syncing = false;
        }
    }

    private void OnThemeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (syncing)
            return;
        if (ThemePicker.SelectedItem is SettingOption<AppTheme> option)
            viewModel.Theme = option.Value;
    }

    private void OnReduceMotionToggled(object sender, RoutedEventArgs e)
    {
        if (syncing)
            return;
        viewModel.ReduceMotion = ReduceMotionToggle.IsOn;
    }
}
