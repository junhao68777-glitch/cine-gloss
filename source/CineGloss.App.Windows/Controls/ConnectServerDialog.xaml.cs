using System.ComponentModel;
using CineGloss.Core.MediaServers;
using CineGloss.Presentation.MediaServers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace CineGloss.App.Windows.Controls;

public sealed partial class ConnectServerDialog : ContentDialog
{
    private readonly ConnectServerViewModel model;
    private readonly CancellationTokenSource lifetime = new();
    private IReadOnlyList<ServerLibraryItem>? renderedLibraries;
    private IReadOnlyList<DiscoveredServer>? renderedDiscovery;
    private ConnectStep? renderedStep;
    private bool allowClose;
    private bool rendering;
    public sealed record DiscoveryRow(DiscoveredServer Server)
    {
        public string Label => $"{Server.Name} · {Server.Kind}";
        public string Address => Server.Address;
    }

    public ConnectServerDialog()
    {
        model = ((App)Application.Current).Services.Provider.GetRequiredService<ConnectServerViewModel>();
        InitializeComponent();
        model.PropertyChanged += OnModelChanged;
        Render();
    }

    internal static async Task ShowAsync(XamlRoot root, MediaServerInfo? server = null, bool libraries = false)
    {
        var dialog = new ConnectServerDialog { XamlRoot = root };
        if (server is not null)
        {
            if (libraries) await dialog.model.StartLibrariesAsync(server, dialog.lifetime.Token);
            else await dialog.model.StartReloginAsync(server, dialog.lifetime.Token);
        }
        try { await dialog.ShowAsync(); }
        finally
        {
            dialog.lifetime.Cancel();
            dialog.model.PropertyChanged -= dialog.OnModelChanged;
            dialog.lifetime.Dispose();
        }
    }

    private async void OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args)
    {
        if (model.Step != ConnectStep.Find) return;
        try { await model.StartAsync(lifetime.Token); }
        catch (OperationCanceledException) { }
    }

    private void OnClosing(ContentDialog sender, ContentDialogClosingEventArgs args)
    {
        if (!allowClose && model.Back()) args.Cancel = true;
    }

    private void OnBack(object sender, RoutedEventArgs e)
    {
        if (!model.Back()) CloseDialog();
    }

    private async void OnNext(object sender, RoutedEventArgs e)
    {
        try
        {
            switch (model.Step)
            {
                case ConnectStep.Find: await model.NextAsync(lifetime.Token); break;
                case ConnectStep.Login:
                    var password = PasswordInput.Password;
                    PasswordInput.Password = "";
                    await model.LoginAsync(password, lifetime.Token);
                    break;
                case ConnectStep.Libraries:
                    await model.FinishAsync(lifetime.Token);
                    if (!model.ShowsProgress && model.Step == ConnectStep.Done) CloseDialog();
                    break;
                case ConnectStep.Done: CloseDialog(); break;
            }
        }
        catch (OperationCanceledException) { }
    }

    private void CloseDialog() { allowClose = true; Hide(); }
    private void OnModelChanged(object? sender, PropertyChangedEventArgs args) => Render();
    private void OnAddressChanged(object sender, TextChangedEventArgs e) { if (!rendering) model.Address = AddressBox.Text; }
    private void OnAddressFocused(object sender, RoutedEventArgs e) { if (!rendering) DiscoveredList.SelectedIndex = -1; }
    private void OnUserChanged(object sender, TextChangedEventArgs e) { if (!rendering) model.UserName = UserBox.Text; }
    private void OnDiscoverySelection(object sender, SelectionChangedEventArgs e)
    {
        if (!rendering) model.SelectedDiscovered = (DiscoveredList.SelectedItem as DiscoveryRow)?.Server;
    }

    private void Render()
    {
        rendering = true;
        var step = model.Step;
        FindStep.Visibility = Visible(step == ConnectStep.Find);
        LoginStep.Visibility = Visible(step == ConnectStep.Login);
        LibrariesStep.Visibility = Visible(step == ConnectStep.Libraries);
        DoneStep.Visibility = Visible(step == ConnectStep.Done);
        Steps.Visibility = Visible(model.ShowsProgress && step != ConnectStep.Done);
        foreach (var (line, stage) in new[] { (First, ConnectStep.Find), (Second, ConnectStep.Login), (Third, ConnectStep.Libraries) })
            line.Background = Brush(step >= stage ? "CgTextBrush" : "CgFill2Brush");
        if (!ReferenceEquals(renderedDiscovery, model.Discovered))
        {
            renderedDiscovery = model.Discovered;
            DiscoveredList.ItemsSource = model.Discovered.Select(server => new DiscoveryRow(server)).ToArray();
        }
        DiscoveredLabel.Visibility = DiscoveredList.Visibility = Visible(model.Discovered.Count > 0);
        if (model.SelectedDiscovered is null) DiscoveredList.SelectedIndex = -1;
        if (!ReferenceEquals(renderedLibraries, model.Libraries))
        {
            renderedLibraries = model.Libraries;
            Choices.Children.Clear();
            foreach (var item in model.Libraries)
            {
                var check = new CheckBox { Content = $"{item.Name}   {item.Detail}", IsChecked = item.IsSelected };
                check.Checked += (_, _) => item.IsSelected = true;
                check.Unchecked += (_, _) => item.IsSelected = false;
                Choices.Children.Add(check);
            }
        }
        if (renderedStep != step)
        {
            if (step == ConnectStep.Login)
                UserBox.Text = model.UserName;
            if (renderedStep is not null)
                DispatcherQueue.TryEnqueue(() => FocusStep(step));
        }
        renderedStep = step;
        FoundText.Text = model.Endpoint is { } endpoint ? $"✓  已找到‘{endpoint.Name}’，是 {endpoint.Kind} 服务器" : "";
        AddressError.Text = model.AddressError ?? "";
        PasswordError.Text = model.PasswordError ?? "";
        AddressError.Visibility = Visible(model.AddressError is not null);
        PasswordError.Visibility = Visible(model.PasswordError is not null);
        if (model.AddressError is not null) AddressBox.BorderBrush = Brush("CgDangerBrush");
        else AddressBox.ClearValue(BorderBrushProperty);
        if (model.PasswordError is not null) PasswordInput.BorderBrush = Brush("CgDangerBrush");
        else PasswordInput.ClearValue(BorderBrushProperty);
        ConnectedText.Text = $"✓  已连接‘{model.Endpoint?.Name}’";
        DoneText.Text = model.DoneText;
        BackButton.Visibility = Visible(step != ConnectStep.Done);
        var backCloses = step == ConnectStep.Find || !model.ShowsProgress || model.ReloginStartsHere;
        BackButton.Content = backCloses ? "取消" : "上一步";
        BackHint.Text = step == ConnectStep.Done || backCloses ? "手柄 B 关闭" : "手柄 B 返回上一步";
        BackButton.IsEnabled = !model.IsBusy;
        NextButton.Content = step switch { ConnectStep.Find => "下一步", ConnectStep.Login => "登录", ConnectStep.Libraries => "完成", _ => "好" };
        NextButton.IsEnabled = !model.IsBusy && (step switch
        {
            ConnectStep.Find => model.SelectedDiscovered is not null || !string.IsNullOrWhiteSpace(model.Address),
            ConnectStep.Login => !string.IsNullOrWhiteSpace(model.UserName),
            ConnectStep.Libraries => model.CanFinish,
            _ => true
        });
        rendering = false;
    }

    private static Brush Brush(string name) => (Brush)Application.Current.Resources[name];
    private static Visibility Visible(bool value) => value ? Visibility.Visible : Visibility.Collapsed;

    private void FocusStep(ConnectStep step)
    {
        if (allowClose || model.Step != step)
            return;
        Control control = step switch
        {
            ConnectStep.Find when model.Discovered.Count > 0 => DiscoveredList,
            ConnectStep.Find => AddressBox,
            ConnectStep.Login when model.ReloginStartsHere => PasswordInput,
            ConnectStep.Login => UserBox,
            ConnectStep.Libraries when Choices.Children.FirstOrDefault() is CheckBox first => first,
            _ => NextButton
        };
        control.Focus(FocusState.Programmatic);
    }
}
