using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CineGloss.App.Windows.Pages;

public sealed partial class HomePage : Page
{
    public HomePage() => InitializeComponent();

    private async void OnOpen(object sender, RoutedEventArgs e) =>
        await ((App)Application.Current).MainWindow.Navigator.OpenFileAsync();
}
