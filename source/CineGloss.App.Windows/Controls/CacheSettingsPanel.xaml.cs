using CineGloss.App.Windows.Themes;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Settings;
using CineGloss.Presentation.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CineGloss.App.Windows.Controls;

public sealed partial class CacheSettingsPanel : UserControl
{
    private readonly CacheSettingsViewModel viewModel;
    private readonly TranslationQueue queue;
    private readonly IUiDispatcher dispatcher;
    private readonly ReloadThrottle throttle;
    private CancellationTokenSource? deleteCts;
    private bool deleting;

    public CacheSettingsPanel()
    {
        var services = ((App)Application.Current).Services.Provider;
        viewModel = services.GetRequiredService<CacheSettingsViewModel>();
        queue = services.GetRequiredService<TranslationQueue>();
        dispatcher = services.GetRequiredService<IUiDispatcher>();
        throttle = new ReloadThrottle(
            services.GetRequiredService<ITimerFactory>(),
            TimeSpan.FromSeconds(1),
            Refresh);
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        ActualThemeChanged += (_, _) => Render();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        queue.Changed += OnQueueChanged;
        Refresh();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        queue.Changed -= OnQueueChanged;
        throttle.Dispose();
        deleteCts?.Cancel();
        deleteCts?.Dispose();
        deleteCts = null;
    }

    private void OnQueueChanged(object? sender, TranslationChanged e) =>
        dispatcher.Post(() => throttle.Request());

    private void Refresh()
    {
        viewModel.Reload();
        Render();
    }

    private void Render()
    {
        SummaryText.Text = viewModel.SummaryText;
        VideosList.Children.Clear();

        var cardBrush = BrowseBrushes.Get(this, "BrowseCardBrush");
        var textBrush = BrowseBrushes.Get(this, "BrowseTextBrush");
        var secondaryBrush = BrowseBrushes.Get(this, "BrowseTextSecondaryBrush");

        foreach (var item in viewModel.Items)
        {
            var row = new Grid
            {
                Background = cardBrush,
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(16, 12, 16, 12),
                ColumnSpacing = 16
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var info = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(new TextBlock
            {
                Text = item.Title,
                Foreground = textBrush,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            info.Children.Add(new TextBlock
            {
                Text = item.StatusText,
                Foreground = secondaryBrush,
                FontSize = 12
            });

            var deleteButton = new Button
            {
                Content = "删除缓存",
                Tag = item.MediaId,
                VerticalAlignment = VerticalAlignment.Center,
                IsEnabled = !deleting
            };
            deleteButton.Click += OnDeleteClick;
            Grid.SetColumn(deleteButton, 1);

            row.Children.Add(info);
            row.Children.Add(deleteButton);
            VideosList.Children.Add(row);
        }
    }

    private async void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if (deleting || sender is not Button { Tag: string mediaId })
            return;

        ErrorText.Visibility = Visibility.Collapsed;
        ErrorText.Text = string.Empty;

        var prompt = viewModel.PrepareDelete(mediaId);
        if (prompt is null)
        {
            Refresh();
            return;
        }

        var content = new StackPanel { Spacing = 10 };
        foreach (var paragraph in prompt.Paragraphs)
            content.Children.Add(new TextBlock { Text = paragraph, TextWrapping = TextWrapping.Wrap });

        CheckBox? glossaryCheck = null;
        if (!string.IsNullOrEmpty(prompt.GlossaryCheckboxText))
        {
            glossaryCheck = new CheckBox { Content = prompt.GlossaryCheckboxText, IsChecked = false };
            content.Children.Add(glossaryCheck);
        }

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = ActualTheme,
            Title = "删除翻译缓存？",
            Content = content,
            PrimaryButtonText = "删除",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;

        deleting = true;
        Render();
        deleteCts?.Cancel();
        deleteCts?.Dispose();
        deleteCts = new CancellationTokenSource();
        try
        {
            var error = await viewModel.DeleteAsync(prompt, glossaryCheck?.IsChecked == true, deleteCts.Token);
            if (!string.IsNullOrEmpty(error))
            {
                ErrorText.Text = error;
                ErrorText.Visibility = Visibility.Visible;
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            deleting = false;
            Render();
        }
    }
}
