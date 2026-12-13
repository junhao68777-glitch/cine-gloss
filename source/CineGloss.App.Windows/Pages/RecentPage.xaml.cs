using CineGloss.App.Windows.Input;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Recent;
using CineGloss.Presentation.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace CineGloss.App.Windows.Pages;

public sealed partial class RecentPage : Page, IGamepadTarget
{
    private readonly RecentViewModel viewModel;
    private readonly MediaServerStates serverStates;
    private readonly LibraryChanges libraryChanges;
    private readonly ReloadThrottle throttle;
    private bool opening;

    public RecentPage()
    {
        InitializeComponent();
        var services = ((App)Application.Current).Services.Provider;
        viewModel = services.GetRequiredService<RecentViewModel>();
        serverStates = services.GetRequiredService<MediaServerStates>();
        libraryChanges = services.GetRequiredService<LibraryChanges>();
        throttle = new(services.GetRequiredService<ITimerFactory>(), TimeSpan.FromSeconds(1), Refresh);
        Loaded += (_, _) =>
        {
            serverStates.Changed += OnSourceChanged;
            libraryChanges.Changed += OnSourceChanged;
            Refresh();
        };
        Unloaded += (_, _) =>
        {
            serverStates.Changed -= OnSourceChanged;
            libraryChanges.Changed -= OnSourceChanged;
            throttle.Dispose();
        };
    }

    private void OnSourceChanged(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(throttle.Request);

    internal void Refresh()
    {
        viewModel.Reload();
        Render();
    }

    private void Render()
    {
        Rows.ItemsSource = viewModel.Items.Select(item => new RecentRow(item)).ToArray();
        ClearButton.IsEnabled = !viewModel.IsEmpty;
        CountText.Text = $"{viewModel.Items.Count} 条";
        CountChip.Visibility = viewModel.IsEmpty ? Visibility.Collapsed : Visibility.Visible;
        EmptyMessage.Visibility = viewModel.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        Rows.Visibility = viewModel.IsEmpty ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void OnRowClicked(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is RecentRow row)
            await OpenRowAsync(row);
    }

    private async Task OpenRowAsync(RecentRow row)
    {
        if (opening)
            return;
        opening = true;
        try { await ((App)Application.Current).OpenPathAsync(row.Item.Path, XamlRoot, () => Delete(row.Item.MediaId)); }
        finally { opening = false; }
    }

    bool IGamepadTarget.TryConfirm(DependencyObject focused)
    {
        if (FindRow(focused) is not { } container || Rows.ItemFromContainer(container) is not RecentRow row || focused is Button)
            return false;

        OpenFocusedRow(row);
        return true;
    }

    private async void OpenFocusedRow(RecentRow row) => await OpenRowAsync(row);

    bool IGamepadTarget.TryMore(DependencyObject focused)
    {
        if (FindRow(focused) is not { } container || Rows.ItemFromContainer(container) is not RecentRow row)
            return false;

        var menu = new MenuFlyout();
        var delete = new MenuFlyoutItem { Text = "删除这条记录" };
        delete.Click += (_, _) => Delete(row.Item.MediaId);
        menu.Items.Add(delete);
        FocusDriver.Track(menu);
        menu.ShowAt(container);
        return true;
    }

    private ListViewItem? FindRow(DependencyObject focused)
    {
        for (var element = focused; element is not null && element != Rows; element = VisualTreeHelper.GetParent(element))
        {
            if (element is ListViewItem item && Rows.IndexFromContainer(item) >= 0)
                return item;
        }
        return null;
    }

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: RecentRow row })
            Delete(row.Item.MediaId);
    }

    private void Delete(string mediaId)
    {
        viewModel.Delete(mediaId);
        Render();
    }

    private async void OnClear(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot, RequestedTheme = ActualTheme, Title = "全部清空观看记录？",
            Content = "所有观看记录和播放位置都会被删除，翻译缓存不受影响",
            PrimaryButtonText = "清空", CloseButtonText = "取消",
            PrimaryButtonStyle = (Style)Application.Current.Resources["CgDangerButtonStyle"],
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            viewModel.ClearAll();
            Render();
        }
    }

    public sealed record RecentRow(RecentItem Item)
    {
        public string MissingText => Item.IsSourceMissing ? "  源文件已移动或删除" : "";
        public string OfflineText => Item.IsOffline ? " · 服务器离线" : "";
        public string ServerText => Item.ServerName is { } server ? $"{server} · " : "";
        public Visibility ServerVisibility => Item.ServerName is null ? Visibility.Collapsed : Visibility.Visible;
        public double ContentOpacity => Item.IsOffline ? 0.58 : 1;
        public Visibility ProgressVisibility => Item.Progress > 0 ? Visibility.Visible : Visibility.Collapsed;
        public ImageSource? Thumbnail => string.IsNullOrWhiteSpace(Item.ImagePath)
            ? null
            : new BitmapImage { DecodePixelWidth = 256, UriSource = new Uri(Item.ImagePath) };
    }
}
