using System.ComponentModel;
using CineGloss.Presentation.Settings;
using CineGloss.Presentation.MediaServers;
using CineGloss.Core.MediaServers;
using CineGloss.App.Windows.Themes;
using Microsoft.UI.Xaml.Media;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Shapes;

namespace CineGloss.App.Windows.Controls;

public sealed partial class LibrarySettingsPanel : UserControl
{
    private readonly LibrarySettingsViewModel viewModel;
    private readonly MediaServerListViewModel servers;
    private readonly KeyedRows<long, LibraryFolderItem, SettingsRow> folderRows;
    private readonly KeyedRows<long, MediaServerRowItem, SettingsRow> serverRows;
    private CancellationTokenSource? testCts;

    public LibrarySettingsPanel()
    {
        var services = ((App)Application.Current).Services.Provider;
        viewModel = services.GetRequiredService<LibrarySettingsViewModel>();
        servers = services.GetRequiredService<MediaServerListViewModel>();
        InitializeComponent();
        folderRows = new(FoldersList, folder => folder.Id, CreateFolderRow,
            (row, folder) => row.Hint = folder.Detail, row => row);
        serverRows = new(ServersList, server => server.Info.Id, CreateServerRow, UpdateServerRow, row => row);
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        servers.PropertyChanged += OnViewModelPropertyChanged;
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
        servers.PropertyChanged -= OnViewModelPropertyChanged;
        servers.Dispose();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e) => Render();

    private void Render()
    {
        folderRows.Show(viewModel.Folders);
        serverRows.Show(servers.Rows);
        ServersBox.Visibility = servers.Rows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        var empty = viewModel.Folders.Count == 0;
        FoldersBox.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        EmptyHint.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        ScanStatusText.Text = viewModel.ScanText;
        RescanButton.IsEnabled = (viewModel.Folders.Count > 0 || servers.Rows.Count > 0) && !viewModel.IsScanning;
        TmdbKeyRow.Hint = viewModel.KeyStatusText;
        ClearTmdbKeyButton.IsEnabled = viewModel.HasKey;
        TestTmdbButton.IsEnabled = viewModel.HasKey;
    }

    private SettingsRow CreateServerRow(MediaServerRowItem server)
    {
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var relogin = ServerButton("重新登录", "CgAccentButtonStyle", async row => await ConnectServerDialog.ShowAsync(XamlRoot, row.Info));
        var libraries = ServerButton("选择媒体库", "CgSmallButtonStyle", async row => await ConnectServerDialog.ShowAsync(XamlRoot, row.Info, libraries: true));
        var disconnect = ServerButton("断开", "CgSmallButtonStyle", DisconnectAsync);
        controls.Children.Add(relogin);
        controls.Children.Add(libraries);
        controls.Children.Add(disconnect);
        var setting = new SettingsRow { Control = controls };
        UpdateServerRow(setting, server);
        return setting;
    }

    private static void UpdateServerRow(SettingsRow setting, MediaServerRowItem server)
    {
        setting.Details.Content = CreateServerDetails(server);
        if (setting.Control is not StackPanel controls)
            return;
        var buttons = controls.Children.Cast<Button>().ToArray();
        foreach (var button in buttons) button.Tag = server;
        buttons[0].Visibility = server.Info.State == ServerState.Expired ? Visibility.Visible : Visibility.Collapsed;
        buttons[1].IsEnabled = server.Info.State == ServerState.Online;
    }

    private static Grid CreateServerDetails(MediaServerRowItem server)
    {
        var details = new Grid { ColumnSpacing = 12 };
        details.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        details.ColumnDefinitions.Add(new ColumnDefinition());
        details.Children.Add(new FontIcon { Glyph = "\uE8F1", FontSize = 20, VerticalAlignment = VerticalAlignment.Center });
        var text = new StackPanel { Spacing = 3 };
        text.Children.Add(new TextBlock { Text = server.Title, TextWrapping = TextWrapping.Wrap });
        var address = Hint(server.Info.Address);
        address.FontFamily = (FontFamily)Application.Current.Resources["CgMonoFontFamily"];
        text.Children.Add(address);
        text.Children.Add(Hint(server.Details));
        var status = new Grid { ColumnSpacing = 6 };
        status.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        status.ColumnDefinitions.Add(new ColumnDefinition());
        var brush = server.Tone switch
        {
            StatusTone.Syncing => "CgAccentBrush",
            StatusTone.Expired => "CgDangerBrush",
            StatusTone.Offline => "CgWarningBrush",
            _ => "CgSuccessBrush"
        };
        status.Children.Add(new Ellipse
        {
            Fill = Palette.Brush(brush), Width = 7, Height = 7, Margin = new Thickness(0, 5, 0, 0),
            VerticalAlignment = VerticalAlignment.Top
        });
        var description = Hint(server.Status);
        Grid.SetColumn(description, 1);
        status.Children.Add(description);
        text.Children.Add(status);
        Grid.SetColumn(text, 1);
        details.Children.Add(text);
        return details;
    }

    private static TextBlock Hint(string text) => new()
    {
        Text = text, Style = (Style)Application.Current.Resources["CgHintTextStyle"]
    };

    private static Button ServerButton(string label, string style, Func<MediaServerRowItem, Task> action)
    {
        var button = new Button { Content = label, Style = (Style)Application.Current.Resources[style] };
        button.Click += async (_, _) =>
        {
            if (button.Tag is MediaServerRowItem row) await action(row);
        };
        return button;
    }

    private async Task DisconnectAsync(MediaServerRowItem row)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"断开‘{row.Info.Name}’？",
            Content = $"这台服务器上的 {row.Info.ItemCount} 部影片会从媒体库和最近观看里移除。翻译缓存保留，以后重新连接这台服务器时接着用。",
            CloseButtonText = "取消",
            PrimaryButtonText = "断开",
            PrimaryButtonStyle = (Style)Application.Current.Resources["CgDangerButtonStyle"],
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            await servers.DisconnectAsync(row, CancellationToken.None);
    }

    private async void OnConnectClick(object sender, RoutedEventArgs args) => await ConnectServerDialog.ShowAsync(XamlRoot);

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
