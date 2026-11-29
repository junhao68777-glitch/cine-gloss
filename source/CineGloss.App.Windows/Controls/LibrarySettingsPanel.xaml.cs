using System.ComponentModel;
using CineGloss.App.Windows.Themes;
using CineGloss.Presentation.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CineGloss.App.Windows.Controls;

public sealed partial class LibrarySettingsPanel : UserControl
{
    private readonly LibrarySettingsViewModel viewModel;
    private CancellationTokenSource? testCts;

    public LibrarySettingsPanel()
    {
        var services = ((App)Application.Current).Services.Provider;
        viewModel = services.GetRequiredService<LibrarySettingsViewModel>();
        InitializeComponent();
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        Loaded += (_, _) => Render();
        ActualThemeChanged += (_, _) => Render();
        Unloaded += OnUnloaded;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        testCts?.Cancel();
        testCts?.Dispose();
        testCts = null;
        viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        viewModel.Dispose();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e) => Render();

    private void Render()
    {
        FoldersList.Children.Clear();
        var cardBrush = BrowseBrushes.Get(this, "BrowseCardBrush");
        var dividerBrush = BrowseBrushes.Get(this, "BrowseDividerBrush");
        var textBrush = BrowseBrushes.Get(this, "BrowseTextBrush");
        var secondaryBrush = BrowseBrushes.Get(this, "BrowseTextSecondaryBrush");

        foreach (var folder in viewModel.Folders)
        {
            var row = new Grid
            {
                Background = cardBrush,
                BorderBrush = dividerBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(16, 12, 16, 12),
                ColumnSpacing = 16
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var info = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(new TextBlock
            {
                Text = folder.Path,
                Foreground = textBrush,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            info.Children.Add(new TextBlock
            {
                Text = folder.Detail,
                Foreground = secondaryBrush,
                FontSize = 12
            });

            var removeButton = new Button
            {
                Content = "移除",
                Tag = folder.Id,
                VerticalAlignment = VerticalAlignment.Center
            };
            removeButton.Click += OnRemoveClick;
            Grid.SetColumn(removeButton, 1);

            row.Children.Add(info);
            row.Children.Add(removeButton);
            FoldersList.Children.Add(row);
        }

        EmptyHint.Visibility = viewModel.Folders.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ScanStatusText.Text = viewModel.ScanText;
        RescanButton.IsEnabled = viewModel.Folders.Count > 0 && !viewModel.IsScanning;
        TmdbKeyStatusText.Text = viewModel.KeyStatusText;
        ClearTmdbKeyButton.IsEnabled = viewModel.HasKey;
        TestTmdbButton.IsEnabled = viewModel.HasKey;
    }

    private async void OnAddFolderClick(object sender, RoutedEventArgs e) =>
        await ((App)Application.Current).AddLibraryFolderAsync();

    private void OnRescanClick(object sender, RoutedEventArgs e) =>
        viewModel.RescanAll();

    private void OnRemoveClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: long rootId })
            viewModel.Remove(rootId);
    }

    private void OnSaveTmdbKeyClick(object sender, RoutedEventArgs e)
    {
        viewModel.SaveKey(TmdbKeyBox.Password);
        TmdbKeyBox.Password = string.Empty;
        TmdbTestResultText.Visibility = Visibility.Collapsed;
    }

    private void OnClearTmdbKeyClick(object sender, RoutedEventArgs e)
    {
        viewModel.ClearKey();
        TmdbTestResultText.Visibility = Visibility.Collapsed;
    }

    private async void OnTestTmdbClick(object sender, RoutedEventArgs e)
    {
        testCts?.Cancel();
        testCts?.Dispose();
        testCts = new CancellationTokenSource();
        TestTmdbButton.IsEnabled = false;
        TmdbTestResultText.Text = "正在测试连接…";
        TmdbTestResultText.Visibility = Visibility.Visible;
        try
        {
            var result = await viewModel.TestConnectionAsync(testCts.Token);
            TmdbTestResultText.Text = result;
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            TestTmdbButton.IsEnabled = viewModel.HasKey;
        }
    }
}
