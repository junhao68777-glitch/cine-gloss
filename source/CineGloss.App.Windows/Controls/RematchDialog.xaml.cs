using CineGloss.Presentation.Library;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.System;

namespace CineGloss.App.Windows.Controls;

public sealed partial class RematchDialog : ContentDialog
{
    private readonly RematchViewModel viewModel;
    private CancellationTokenSource? searchCts;

    public bool Matched { get; private set; }
    public bool RequestedSettings { get; private set; }

    public RematchDialog(RematchViewModel viewModel)
    {
        this.viewModel = viewModel;
        InitializeComponent();
        QueryBox.Text = viewModel.Query;
        SyncUi();
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (viewModel.IsConfigured && !string.IsNullOrWhiteSpace(viewModel.Query))
            await RunSearchAsync();
    }

    private void OnClosed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        searchCts?.Cancel();
        searchCts?.Dispose();
        searchCts = null;
    }

    private async void OnSearchClick(object sender, RoutedEventArgs e) => await RunSearchAsync();

    private async void OnQueryKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            await RunSearchAsync();
        }
    }

    private async Task RunSearchAsync()
    {
        searchCts?.Cancel();
        searchCts?.Dispose();
        searchCts = new CancellationTokenSource();
        viewModel.Query = QueryBox.Text;
        SearchButton.IsEnabled = false;
        try
        {
            await viewModel.SearchAsync(searchCts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            SearchButton.IsEnabled = true;
        }
        SyncUi();
    }

    private async void OnResultClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not CandidateRow row)
            return;
        ResultsList.IsEnabled = false;
        SearchButton.IsEnabled = false;
        try
        {
            if (await viewModel.ChooseAsync(row.Item))
            {
                Matched = true;
                Hide();
                return;
            }
        }
        finally
        {
            ResultsList.IsEnabled = true;
            SearchButton.IsEnabled = true;
        }
        SyncUi();
    }

    private void OnGoSettingsClick(object sender, RoutedEventArgs e)
    {
        RequestedSettings = true;
        Hide();
    }

    private void SyncUi()
    {
        ResultsList.ItemsSource = viewModel.Results.Select(item => new CandidateRow(item)).ToArray();
        var hasStatus = !string.IsNullOrWhiteSpace(viewModel.StatusText);
        StatusRow.Visibility = hasStatus ? Visibility.Visible : Visibility.Collapsed;
        StatusText.Text = viewModel.StatusText;
        GoSettingsButton.Visibility = !viewModel.IsConfigured ? Visibility.Visible : Visibility.Collapsed;
    }

    public sealed record CandidateRow(CandidateItem Item)
    {
        public ImageSource? Thumbnail => string.IsNullOrWhiteSpace(Item.ThumbnailUrl)
            ? null
            : new BitmapImage { DecodePixelWidth = 92, UriSource = new Uri(Item.ThumbnailUrl) };
    }
}
