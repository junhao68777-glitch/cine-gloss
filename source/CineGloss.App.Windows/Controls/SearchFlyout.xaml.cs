using CineGloss.Core.Abstractions;
using CineGloss.Presentation.Library;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.System;

namespace CineGloss.App.Windows.Controls;

public sealed partial class SearchFlyout : UserControl
{
    private readonly SearchViewModel viewModel;

    public event EventHandler<long>? TitleSelected;
    public event EventHandler? CloseRequested;

    public SearchFlyout()
    {
        var services = ((App)Application.Current).Services.Provider;
        viewModel = new SearchViewModel(
            services.GetRequiredService<ILibraryRepository>(),
            services.GetRequiredService<LibraryImages>());
        InitializeComponent();
    }

    public void PrepareAndFocus()
    {
        QueryBox.Text = string.Empty;
        viewModel.Query = string.Empty;
        SyncUi();
        QueryBox.Focus(FocusState.Programmatic);
    }

    private void OnQueryTextChanged(object sender, TextChangedEventArgs e)
    {
        viewModel.Query = QueryBox.Text;
        SyncUi();
    }

    private void OnQueryKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Down && ResultsList.Items.Count > 0)
        {
            e.Handled = true;
            if (ResultsList.ContainerFromIndex(0) is Control first)
                first.Focus(FocusState.Keyboard);
            else
                ResultsList.Focus(FocusState.Keyboard);
        }
        else if (e.Key == VirtualKey.Enter && viewModel.Results.Count > 0)
        {
            e.Handled = true;
            TitleSelected?.Invoke(this, viewModel.Results[0].TitleId);
        }
        else if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnResultsKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnResultClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is SearchRow row)
            TitleSelected?.Invoke(this, row.Item.TitleId);
    }

    private void SyncUi()
    {
        ResultsList.ItemsSource = viewModel.Results.Select(item => new SearchRow(item)).ToArray();
        var hasStatus = !string.IsNullOrWhiteSpace(viewModel.StatusText);
        StatusText.Text = viewModel.StatusText;
        StatusText.Visibility = hasStatus ? Visibility.Visible : Visibility.Collapsed;
        ResultsList.Visibility = viewModel.Results.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    public sealed record SearchRow(SearchResultItem Item)
    {
        public ImageSource? Thumbnail => string.IsNullOrWhiteSpace(Item.ImagePath)
            ? null
            : new BitmapImage { DecodePixelWidth = 96, UriSource = new Uri(Item.ImagePath) };
    }
}
