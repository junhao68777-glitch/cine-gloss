using CineGloss.Presentation.Recent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CineGloss.App.Windows.Pages;

public sealed partial class RecentPage : Page
{
    private readonly RecentViewModel viewModel;
    private bool opening;

    public RecentPage()
    {
        InitializeComponent();
        viewModel = ((App)Application.Current).Services.Provider.GetRequiredService<RecentViewModel>();
    }

    internal void Refresh()
    {
        viewModel.Reload();
        Render();
    }

    private void Render()
    {
        Rows.ItemsSource = viewModel.Items.Select(item => new RecentRow(item)).ToArray();
        ClearButton.IsEnabled = !viewModel.IsEmpty;
        EmptyMessage.Visibility = viewModel.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        Rows.Visibility = viewModel.IsEmpty ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void OnRowClicked(object sender, ItemClickEventArgs e)
    {
        if (opening || e.ClickedItem is not RecentRow row)
            return;
        opening = true;
        try { await ((App)Application.Current).OpenPathAsync(row.Item.Path, XamlRoot, () => Delete(row.Item.MediaId)); }
        finally { opening = false; }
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
            XamlRoot = XamlRoot, Title = "全部清空观看记录？",
            Content = "所有观看记录和播放位置都会被删除，翻译缓存不受影响",
            PrimaryButtonText = "清空", CloseButtonText = "取消", DefaultButton = ContentDialogButton.Close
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
    }
}
