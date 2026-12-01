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
            ReduceMotionToggle.IsOn = viewModel.ReduceMotion;
        }
        finally
        {
            syncing = false;
        }
    }

    private void OnReduceMotionToggled(object sender, RoutedEventArgs e)
    {
        if (syncing)
            return;
        viewModel.ReduceMotion = ReduceMotionToggle.IsOn;
    }
}
