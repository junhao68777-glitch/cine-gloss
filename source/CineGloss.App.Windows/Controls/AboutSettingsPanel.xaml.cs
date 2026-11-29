using System.Diagnostics;
using CineGloss.Presentation.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CineGloss.App.Windows.Controls;

public sealed partial class AboutSettingsPanel : UserControl
{
    public AboutSettingsPanel()
    {
        var services = ((App)Application.Current).Services.Provider;
        var viewModel = services.GetRequiredService<AboutViewModel>();
        InitializeComponent();

        VersionText.Text = viewModel.VersionText;
        UpdateRowText.Text = viewModel.UpdateRowText;
        UpdateRowText.Visibility = string.IsNullOrEmpty(viewModel.UpdateRowText)
            ? Visibility.Collapsed
            : Visibility.Visible;
        SourceLink.NavigateUri = new Uri(AboutViewModel.SourceUrl);
        DataSourceText.Text = AboutViewModel.DataSourceText;

        var licensesDir = Path.Combine(AppContext.BaseDirectory, "licenses");
        LicensesFolderButton.Visibility = Directory.Exists(licensesDir) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnViewLicenseClick(object sender, RoutedEventArgs e) =>
        OpenWithNotepad(Path.Combine(AppContext.BaseDirectory, "LICENSE"));

    private void OnViewNoticesClick(object sender, RoutedEventArgs e) =>
        OpenWithNotepad(Path.Combine(AppContext.BaseDirectory, "THIRD-PARTY-NOTICES.md"));

    private void OnOpenLicensesFolderClick(object sender, RoutedEventArgs e)
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "licenses");
        if (Directory.Exists(dir))
            Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = false });
    }

    private static void OpenWithNotepad(string path)
    {
        if (File.Exists(path))
            Process.Start(new ProcessStartInfo("notepad.exe", path) { UseShellExecute = false });
    }
}
