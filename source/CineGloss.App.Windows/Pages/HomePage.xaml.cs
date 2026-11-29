using CineGloss.Core.Library;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CineGloss.App.Windows.Pages;

public sealed partial class HomePage : Page
{
    private readonly ILibraryService library;
    private readonly LibraryChanges changes;

    public HomePage()
    {
        var services = ((App)Application.Current).Services.Provider;
        library = services.GetRequiredService<ILibraryService>();
        changes = services.GetRequiredService<LibraryChanges>();
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        changes.Changed += OnLibraryChanged;
        UpdateState();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e) =>
        changes.Changed -= OnLibraryChanged;

    private void OnLibraryChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(UpdateState);

    private void UpdateState()
    {
        var empty = library.Roots.Count == 0;
        EmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        ContentState.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void OnOpen(object sender, RoutedEventArgs e) =>
        await ((App)Application.Current).MainWindow.Navigator.OpenFileAsync();

    private async void OnAddFolder(object sender, RoutedEventArgs e) =>
        await ((App)Application.Current).AddLibraryFolderAsync();
}
