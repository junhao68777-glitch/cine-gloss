using System.ComponentModel;
using System.Diagnostics;
using CineGloss.Presentation.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CineGloss.App.Windows.Controls;

public sealed partial class AboutSettingsPanel : UserControl
{
    private readonly AboutViewModel viewModel;
    private readonly UpdateViewModel updates;
    private bool confirmingRestart;

    public AboutSettingsPanel()
    {
        var services = ((App)Application.Current).Services.Provider;
        viewModel = services.GetRequiredService<AboutViewModel>();
        updates = services.GetRequiredService<UpdateViewModel>();
        InitializeComponent();

        VersionText.Text = viewModel.VersionText;
        SourceLink.NavigateUri = new Uri(AboutViewModel.SourceUrl);
        ReleasesLink.NavigateUri = new Uri(AboutViewModel.ReleasesUrl);
        DataSourceText.Text = AboutViewModel.DataSourceText;

        var licensesDir = Path.Combine(AppContext.BaseDirectory, "licenses");
        LicensesFolderButton.Visibility = Directory.Exists(licensesDir) ? Visibility.Visible : Visibility.Collapsed;

        if (!string.IsNullOrEmpty(viewModel.UpdateRowText))
        {
            StaticUpdateRow.Visibility = Visibility.Visible;
            UpdateRowText.Text = viewModel.UpdateRowText;
            ReleasesLink.Visibility = viewModel.IsPortable ? Visibility.Visible : Visibility.Collapsed;
        }
        else
        {
            UpdateButtonsRow.Visibility = Visibility.Visible;
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            RenderUpdateState();
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        updates.PropertyChanged += OnUpdatesChanged;
        RenderUpdateState();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e) =>
        updates.PropertyChanged -= OnUpdatesChanged;

    private void OnUpdatesChanged(object? sender, PropertyChangedEventArgs e) => RenderUpdateState();

    private void RenderUpdateState()
    {
        UpdateStatusText.Text = updates.StatusText;
        UpdateStatusText.Visibility = string.IsNullOrEmpty(updates.StatusText) ? Visibility.Collapsed : Visibility.Visible;

        RestartUpdateButton.Visibility = updates.CanRestart ? Visibility.Visible : Visibility.Collapsed;
        DownloadUpdateButton.Visibility = !updates.CanRestart && updates.CanDownload ? Visibility.Visible : Visibility.Collapsed;
        DownloadUpdateButton.Content = updates.Stage == UpdateStage.DownloadFailed ? "重试" : "下载更新";
        CheckUpdateButton.Visibility = !updates.CanRestart && !updates.CanDownload && updates.CanCheck ? Visibility.Visible : Visibility.Collapsed;
        AutoDownloadRow.Visibility = updates.ShowsAutoDownload ? Visibility.Visible : Visibility.Collapsed;
        AutoDownloadSwitch.IsOn = updates.AutoDownload;
    }

    private void OnAutoDownloadToggled(object sender, RoutedEventArgs e) =>
        updates.AutoDownload = ((ToggleSwitch)sender).IsOn;

    private async void OnCheckUpdateClick(object sender, RoutedEventArgs e) =>
        await updates.CheckAsync(CancellationToken.None);

    private async void OnDownloadUpdateClick(object sender, RoutedEventArgs e) =>
        await updates.DownloadAsync(CancellationToken.None);

    private async void OnRestartUpdateClick(object sender, RoutedEventArgs e)
    {
        if (confirmingRestart || !updates.CanRestart)
            return;
        if (updates.RestartConfirmation is { } message)
        {
            confirmingRestart = true;
            try
            {
                var dialog = new ContentDialog
                {
                    XamlRoot = XamlRoot,
                    RequestedTheme = ActualTheme,
                    Title = "立即重启？",
                    Content = message,
                    PrimaryButtonText = "立即重启",
                    CloseButtonText = "取消",
                    DefaultButton = ContentDialogButton.Close
                };
                if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                    return;
            }
            finally
            {
                confirmingRestart = false;
            }
        }
        updates.Restart();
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
