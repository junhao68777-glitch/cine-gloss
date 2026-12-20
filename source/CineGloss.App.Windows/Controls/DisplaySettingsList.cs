using CineGloss.Core.Playback;
using CineGloss.Presentation.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace CineGloss.App.Windows.Controls;

/// <summary>
/// Settings → 播放 → 显示设备 (UX-SET-08): one row per connected screen with its kind, and the prompts that ask the
/// user to set the TV or projector itself when a TV kind is chosen.
/// </summary>
public sealed partial class DisplaySettingsList : UserControl
{
    private readonly DisplaySettingsViewModel viewModel;
    private readonly StackPanel rows = new();
    private bool prompting;

    public DisplaySettingsList()
    {
        viewModel = ((App)Application.Current).Services.Provider.GetRequiredService<DisplaySettingsViewModel>();
        var panel = new StackPanel();
        panel.Children.Add(new Border { Style = Resource<Style>("CgListStyle"), Child = rows });
        panel.Children.Add(new TextBlock
        {
            Style = Resource<Style>("CgHintTextStyle"), Margin = new Thickness(4, 8, 4, 0), Text = DisplaySettingsViewModel.Footnote
        });
        Content = panel;
        IsTabStop = false;
        Loaded += (_, _) => Render();
    }

    private static T Resource<T>(string key) => (T)Application.Current.Resources[key];

    private void Render()
    {
        rows.Children.Clear();
        var list = viewModel.LoadRows();
        if (list.Count == 0)
        {
            rows.Children.Add(new SettingsRow { Label = "没有读到屏幕信息" });
            return;
        }
        foreach (var row in list)
        {
            var detail = row.HasAppWindow ? $"{row.Detail} · 窗口所在" : row.Detail;
            var picker = new DropdownBox { MinWidth = 236 };
            picker.Items = viewModel.KindOptions.Select(option => new DropdownItem(option.Label, Value: option.Value)).ToArray();
            picker.SelectedIndex = IndexOf(row.Kind);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(picker, $"{row.Name} 的显示设备类型");
            picker.SelectionChanged += async (_, _) => await OnKindPickedAsync(row, picker);
            rows.Children.Add(new SettingsRow
            {
                Label = row.Name,
                Hint = row.HdrNote is { } note ? $"{detail}\n{note}" : detail,
                Control = picker
            });
        }
    }

    private int IndexOf(DisplayKind kind) => viewModel.KindOptions.ToList().FindIndex(option => option.Value == kind);

    private async Task OnKindPickedAsync(DisplayRow row, DropdownBox picker)
    {
        if (prompting || picker.SelectedItem?.Value is not DisplayKind kind)
            return;
        var previous = viewModel.KindOf(row.Id);
        if (kind == previous)
            return;
        prompting = true;
        try
        {
            if (viewModel.SetupPrompt(row.Name, kind) is { } prompt && !await ConfirmAsync(prompt))
            {
                picker.SelectedIndex = IndexOf(previous);
                return;
            }
            viewModel.SetKind(row.Id, kind);
            if (DisplaySettingsViewModel.RevertNotice(row.Name, previous, kind) is { } notice)
                await NotifyAsync(notice);
        }
        finally
        {
            prompting = false;
        }
    }

    private async Task<bool> ConfirmAsync(DisplaySetupPrompt prompt)
    {
        var content = new StackPanel { Spacing = 12, MaxWidth = 460 };
        content.Children.Add(new TextBlock { Text = prompt.Intro, TextWrapping = TextWrapping.Wrap, Foreground = Resource<Brush>("CgSubBrush") });
        var steps = new StackPanel();
        foreach (var (item, value) in prompt.Steps)
        {
            var line = new Grid { ColumnSpacing = 12, Padding = new Thickness(14, 8, 14, 8) };
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.Children.Add(new TextBlock { Text = item, Foreground = Resource<Brush>("CgFaintBrush") });
            var text = new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold };
            Grid.SetColumn(text, 1);
            line.Children.Add(text);
            steps.Children.Add(line);
        }
        content.Children.Add(new Border { Style = Resource<Style>("CgListStyle"), Child = steps });
        if (prompt.Warning is { } warning)
        {
            content.Children.Add(new Border
            {
                Background = Resource<Brush>("CgWarningSoftBrush"), CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 10, 12, 10),
                Child = new TextBlock { Text = warning, TextWrapping = TextWrapping.Wrap, FontSize = 13, Foreground = Resource<Brush>("CgWarningBrush") }
            });
        }
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = ActualTheme,
            Title = prompt.Title,
            Content = content,
            PrimaryButtonText = "已设置好",
            PrimaryButtonStyle = Resource<Style>("CgPrimaryButtonStyle"),
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private async Task NotifyAsync(DisplayRevertNotice notice)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = ActualTheme,
            Title = notice.Title,
            Content = new TextBlock { Text = notice.Message, TextWrapping = TextWrapping.Wrap },
            CloseButtonText = "知道了",
            CloseButtonStyle = Resource<Style>("CgPrimaryButtonStyle"),
            DefaultButton = ContentDialogButton.Close
        };
        await dialog.ShowAsync();
    }
}
