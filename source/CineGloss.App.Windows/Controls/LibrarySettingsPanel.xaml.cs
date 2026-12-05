using System.ComponentModel;
using CineGloss.Presentation.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CineGloss.App.Windows.Controls;

public sealed partial class LibrarySettingsPanel : UserControl
{
    private readonly LibrarySettingsViewModel viewModel;
    private readonly KeyedRows<long, LibraryFolderItem, SettingsRow> folderRows;
    private CancellationTokenSource? testCts;

    public LibrarySettingsPanel()
    {
        var services = ((App)Application.Current).Services.Provider;
        viewModel = services.GetRequiredService<LibrarySettingsViewModel>();
        InitializeComponent();
        folderRows = new(FoldersList, folder => folder.Id, CreateFolderRow,
            (row, folder) => row.Hint = folder.Detail, row => row);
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
        folderRows.Show(viewModel.Folders);
        var empty = viewModel.Folders.Count == 0;
        FoldersBox.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        EmptyHint.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        ScanStatusText.Text = viewModel.ScanText;
        RescanButton.IsEnabled = viewModel.Folders.Count > 0 && !viewModel.IsScanning;
        TmdbKeyRow.Hint = viewModel.KeyStatusText;
        ClearTmdbKeyButton.IsEnabled = viewModel.HasKey;
        TestTmdbButton.IsEnabled = viewModel.HasKey;
    }

    private SettingsRow CreateFolderRow(LibraryFolderItem folder)
    {
        var removeButton = new Button
        {
            Content = "移除", Tag = folder.Id, Style = (Style)Application.Current.Resources["CgSmallButtonStyle"]
        };
        removeButton.Click += OnRemoveClick;
        return new SettingsRow { Label = folder.Path, Hint = folder.Detail, Control = removeButton };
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
        TmdbTestRow.Hint = "用这个 Key 请求一次 TMDB，检查是否可用";
    }

    private void OnClearTmdbKeyClick(object sender, RoutedEventArgs e)
    {
        viewModel.ClearKey();
        TmdbTestRow.Hint = "用这个 Key 请求一次 TMDB，检查是否可用";
    }

    private async void OnTestTmdbClick(object sender, RoutedEventArgs e)
    {
        testCts?.Cancel();
        testCts?.Dispose();
        testCts = new CancellationTokenSource();
        TestTmdbButton.IsEnabled = false;
        TmdbTestRow.Hint = "正在测试连接…";
        try
        {
            var result = await viewModel.TestConnectionAsync(testCts.Token);
            TmdbTestRow.Hint = result;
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
