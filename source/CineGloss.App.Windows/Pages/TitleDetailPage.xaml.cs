using System.Globalization;
using CineGloss.App.Windows.Controls;
using CineGloss.App.Windows.Input;
using CineGloss.App.Windows.Themes;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Navigation;
using CineGloss.Presentation.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Shapes;

namespace CineGloss.App.Windows.Pages;

public sealed partial class TitleDetailPage : Page, IGamepadSwitchTarget, IGamepadTarget, IBackdropPage
{
    private const int FactColumns = 4;
    private const double CastPhoto = 124;

    private readonly LibraryChanges changes;
    private readonly MediaServerStates serverStates;
    private readonly TranslationQueue queue;
    private readonly IMetadataService metadata;
    private readonly ReloadThrottle throttle;
    private TitleDetailViewModel? viewModel;
    private bool dialogOpen;
    private bool overviewExpanded;
    private string? shownBackdrop;
    private string? shownLogo;

    public TitleDetailPage()
    {
        var services = ((App)Application.Current).Services.Provider;
        changes = services.GetRequiredService<LibraryChanges>();
        serverStates = services.GetRequiredService<MediaServerStates>();
        queue = services.GetRequiredService<TranslationQueue>();
        metadata = services.GetRequiredService<IMetadataService>();
        throttle = new ReloadThrottle(services.GetRequiredService<ITimerFactory>(), TimeSpan.FromSeconds(1), Refresh);
        InitializeComponent();
        SeasonSwitch.SelectionChanged += OnSeasonChanged;
        SizeChanged += (_, e) => ApplySize(e.NewSize);
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public double ScrollOffset => DetailScroll.VerticalOffset;

    public event EventHandler<double>? ScrollOffsetChanged;

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        var titleId = e.Parameter is long id ? id : 0L;
        var services = ((App)Application.Current).Services.Provider;
        var choices = services.GetRequiredService<ISubtitleChoiceRepository>();
        viewModel = new TitleDetailViewModel(
            titleId,
            services.GetRequiredService<ILibraryRepository>(),
            services.GetRequiredService<IWatchHistoryRepository>(),
            services.GetRequiredService<LibraryImages>(),
            id => queue.StatusOf(id, choices.Find(id)?.TrackId),
            services.GetRequiredService<IMediaAvailability>(), serverStates, File.Exists);
        overviewExpanded = false;
        Refresh();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        changes.Changed += OnSourceChanged;
        serverStates.Changed += OnSourceChanged;
        queue.Changed += OnTranslationChanged;
        Refresh();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        changes.Changed -= OnSourceChanged;
        serverStates.Changed -= OnSourceChanged;
        queue.Changed -= OnTranslationChanged;
        throttle.Dispose();
    }

    private void OnSourceChanged(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(throttle.Request);
    private void OnTranslationChanged(object? sender, TranslationChanged e) => DispatcherQueue.TryEnqueue(throttle.Request);

    private void OnViewChanged(object? sender, ScrollViewerViewChangedEventArgs e) =>
        ScrollOffsetChanged?.Invoke(this, DetailScroll.VerticalOffset);

    /// <summary>The title block starts at about 22% of the window height; the big title scales with the width.</summary>
    private void ApplySize(global::Windows.Foundation.Size size)
    {
        TopBlock.Margin = new Thickness(56, Math.Max(96, size.Height * 0.22), 56, 0);
        TitleText.FontSize = Math.Clamp(size.Width * 0.06, 50, 88);
        TitleText.LineHeight = TitleText.FontSize * 0.95;
        LogoImage.MaxWidth = Math.Min(620, size.Width * 0.48);
        // Facts and file cells keep equal columns up to 1100px wide (star columns in a left-aligned grid would shrink).
        var blockWidth = Math.Max(0, Math.Min(1100, size.Width - 112));
        FactsGrid.Width = blockWidth;
        FileInfoGrid.Width = blockWidth;
    }

    private void Refresh()
    {
        if (viewModel is null)
            return;

        viewModel.Reload();
        MissingMessage.Visibility = viewModel.Exists ? Visibility.Collapsed : Visibility.Visible;
        DetailRoot.Visibility = viewModel.Exists ? Visibility.Visible : Visibility.Collapsed;
        if (!viewModel.Exists)
            return;

        RenderHeader();
        RenderButtons();
        RenderSeasonsAndEpisodes();
        RenderFilesList();
        RenderCast();
        RenderFacts();
        RenderFileInfo();
        RenderSources();
        SourceNote.Visibility = viewModel.UsesTmdb || viewModel.ServerMetadataNote is not null ? Visibility.Visible : Visibility.Collapsed;
        SourceNote.Text = viewModel.ServerMetadataNote ?? "片名、简介、演员和图片来自 TMDB（本产品使用 TMDB API，但未获 TMDB 认可或认证）";
    }

    // ---- Top block (UX-BRW-05) ----

    private void RenderHeader()
    {
        if (viewModel is null)
            return;

        var backdrop = viewModel.BackdropPath;
        if (backdrop != shownBackdrop)
        {
            shownBackdrop = backdrop;
            BackdropImage.Source = string.IsNullOrWhiteSpace(backdrop) ? null : new BitmapImage(new Uri(backdrop));
        }

        var big = viewModel.OriginalTitle ?? viewModel.Title;
        TitleText.Text = big;
        LocalTitleText.Text = viewModel.OriginalTitle is null ? "" : viewModel.Title;
        LocalTitleText.Visibility = viewModel.OriginalTitle is null ? Visibility.Collapsed : Visibility.Visible;
        if (viewModel.LogoPath != shownLogo)
        {
            shownLogo = viewModel.LogoPath;
            LogoImage.Source = string.IsNullOrWhiteSpace(shownLogo) ? null : new BitmapImage(new Uri(shownLogo));
        }
        var hasLogo = LogoImage.Source is not null;
        LogoImage.Visibility = hasLogo ? Visibility.Visible : Visibility.Collapsed;
        TitleText.Visibility = hasLogo ? Visibility.Collapsed : Visibility.Visible;
        LogoImage.SetValue(Microsoft.UI.Xaml.Automation.AutomationProperties.NameProperty, big);

        MetaRow.Children.Clear();
        foreach (var part in viewModel.Meta)
        {
            if (MetaRow.Children.Count > 0)
                MetaRow.Children.Add(MetaDot());
            MetaRow.Children.Add(MetaCell(new TextBlock
            {
                Text = part,
                FontSize = 14,
                Foreground = Palette.Brush("CgSubBrush"),
                VerticalAlignment = VerticalAlignment.Center
            }));
        }
        MetaRow.Visibility = MetaRow.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        SpecRow.Children.Clear();
        foreach (var tag in viewModel.SpecTags)
            SpecRow.Children.Add(SpecTagView(tag));
        SpecRow.Visibility = SpecRow.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        // English on top in white italics, Chinese below in the secondary colour; either may be missing.
        TaglineEnText.Text = viewModel.TaglineEn ?? "";
        TaglineEnText.Visibility = string.IsNullOrWhiteSpace(viewModel.TaglineEn) ? Visibility.Collapsed : Visibility.Visible;
        TaglineText.Text = viewModel.Tagline ?? "";
        TaglineText.Visibility = string.IsNullOrWhiteSpace(viewModel.Tagline) ? Visibility.Collapsed : Visibility.Visible;
        TaglineBlock.Visibility = TaglineEnText.Visibility == Visibility.Visible || TaglineText.Visibility == Visibility.Visible
            ? Visibility.Visible
            : Visibility.Collapsed;

        OverviewText.Text = viewModel.Overview ?? string.Empty;
        OverviewText.Visibility = string.IsNullOrWhiteSpace(viewModel.Overview) ? Visibility.Collapsed : Visibility.Visible;
        ApplyOverviewClamp();
    }

    private static Grid MetaCell(UIElement content)
    {
        var cell = new Grid { Height = 24 };
        cell.Children.Add(content);
        return cell;
    }

    private static Grid MetaDot() => MetaCell(new Ellipse
    {
        Width = 3,
        Height = 3,
        Fill = Palette.Brush("CgFaintBrush"),
        VerticalAlignment = VerticalAlignment.Center
    });

    /// <summary>UX-VIS-19: 22px high, 5px corners, 11px bold; the key tag is solid white, the rest 38% white outline.</summary>
    private static Border SpecTagView(SpecTag tag) => new()
    {
        Height = 22,
        Padding = new Thickness(7, 0, 7, 0),
        CornerRadius = new CornerRadius(5),
        BorderThickness = new Thickness(1),
        BorderBrush = Palette.Brush(tag.IsKey ? "CgOnPictureBrush" : "CgSpecTagLineBrush"),
        Background = tag.IsKey ? Palette.Brush("CgOnPictureBrush") : null,
        Child = new TextBlock
        {
            Text = tag.Text,
            FontSize = 11,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            CharacterSpacing = 40,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = Palette.Brush(tag.IsKey ? "CgOnPrimaryBrush" : "CgSpecTagTextBrush")
        }
    };

    /// <summary>The overview folds to three lines; clicking it or "更多" shows the full text (UX-BRW-05).</summary>
    private void ApplyOverviewClamp()
    {
        OverviewText.MaxLines = overviewExpanded ? 0 : 3;
        MoreButton.Visibility = !overviewExpanded && OverviewText.IsTextTrimmed ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnOverviewTrimmedChanged(TextBlock sender, IsTextTrimmedChangedEventArgs args) => ApplyOverviewClamp();

    private void OnOverviewTapped(object sender, TappedRoutedEventArgs e) => ExpandOverview();

    private void OnMoreClick(object sender, RoutedEventArgs e) => ExpandOverview();

    private void ExpandOverview()
    {
        if (overviewExpanded || !OverviewText.IsTextTrimmed)
            return;
        overviewExpanded = true;
        ApplyOverviewClamp();
    }

    // ---- Buttons (UX-BRW-06) ----

    private void RenderButtons()
    {
        if (viewModel is null)
            return;
        PrimaryText.Text = viewModel.PrimaryLabel;
        PrimaryButton.IsEnabled = viewModel.Primary is not null;
        FromStartButton.Visibility = viewModel.FromStart is not null ? Visibility.Visible : Visibility.Collapsed;
        TranslationText.Text = viewModel.TranslationLabel;
        TranslationDot.Fill = Palette.Brush(viewModel.TranslationTone switch
        {
            StatusTone.Success => "CgSuccessBrush",
            StatusTone.Warning => "CgWarningBrush",
            StatusTone.Accent => "CgAccentBrush",
            _ => "CgFaintBrush"
        });
        TranslationButton.Visibility = viewModel.Primary is not null ? Visibility.Visible : Visibility.Collapsed;
        RematchButton.Content = viewModel.RematchLabel;
        RematchButton.Visibility = viewModel.ServerMetadataNote is null ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---- Seasons and episodes (UX-BRW-07) ----

    private void RenderSeasonsAndEpisodes()
    {
        if (viewModel is null || viewModel.Kind != MediaKind.Tv || viewModel.Seasons.Count == 0)
        {
            EpisodesSection.Visibility = Visibility.Collapsed;
            EpisodesRow.Children.Clear();
            return;
        }

        var labels = viewModel.Seasons.Select(s => string.Create(CultureInfo.InvariantCulture, $"第 {s} 季")).ToArray();
        if (!labels.SequenceEqual(SeasonSwitch.Items))
            SeasonSwitch.Items = labels;
        SeasonSwitch.SelectedIndex = viewModel.SelectedSeason is { } selected ? IndexOf(viewModel.Seasons, selected) : -1;
        FillCards(EpisodesRow, viewModel.Episodes);
        EpisodesSection.Visibility = Visibility.Visible;
    }

    private static int IndexOf(IReadOnlyList<int> list, int value)
    {
        for (var i = 0; i < list.Count; i++)
        {
            if (list[i] == value)
                return i;
        }
        return -1;
    }

    private void FillCards(StackPanel host, IReadOnlyList<WideCardItem> items)
    {
        // Reuse the cards in place so a translation tick does not rebuild the row (and lose focus).
        while (host.Children.Count > items.Count)
            host.Children.RemoveAt(host.Children.Count - 1);
        for (var i = 0; i < items.Count; i++)
        {
            if (i < host.Children.Count)
            {
                ((WideCard)host.Children[i]).Item = items[i];
                continue;
            }
            var card = new WideCard { Item = items[i], Layout = WideCardLayout.Episode, Width = WideCard.EpisodeWidth };
            card.Activated += OnCardActivated;
            host.Children.Add(card);
        }
    }

    private void OnSeasonChanged(object? sender, int index)
    {
        if (viewModel is null || index < 0 || index >= viewModel.Seasons.Count)
            return;
        if (viewModel.SelectSeason(viewModel.Seasons[index]))
        {
            RenderSeasonsAndEpisodes();
            RenderButtons();
            RenderSources();
            RenderFileInfo();
            EpisodesScroll.ChangeView(0, null, null, disableAnimation: true);
        }
    }

    private void RenderFilesList()
    {
        if (viewModel is null || viewModel.Files.Count == 0)
        {
            FilesListSection.Visibility = Visibility.Collapsed;
            FilesRow.Children.Clear();
            return;
        }
        FillCards(FilesRow, viewModel.Files);
        FilesListSection.Visibility = Visibility.Visible;
    }

    // ---- Cast, facts and file info (UX-BRW-12, UX-BRW-13) ----

    private void RenderCast()
    {
        CastRow.Children.Clear();
        if (viewModel is null || viewModel.Cast.Count == 0)
        {
            CastSection.Visibility = Visibility.Collapsed;
            return;
        }
        foreach (var person in viewModel.Cast)
            CastRow.Children.Add(CastCard(person));
        CastSection.Visibility = Visibility.Visible;
    }

    /// <summary>A round photo with name and character; focusable so a gamepad can move through the cast row.</summary>
    private static Button CastCard(CastItem person)
    {
        var photo = new Grid { Width = CastPhoto, Height = CastPhoto };
        photo.Children.Add(new Ellipse { Fill = Palette.Brush("CgFill2Brush") });
        photo.Children.Add(new TextBlock
        {
            Text = person.Name.Length > 0 ? person.Name[..1] : "?",
            FontSize = 36,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = Palette.Brush("CgSubBrush"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        });
        if (!string.IsNullOrWhiteSpace(person.PhotoPath))
        {
            photo.Children.Add(new Ellipse
            {
                Fill = new ImageBrush
                {
                    Stretch = Stretch.UniformToFill,
                    ImageSource = new BitmapImage { DecodePixelWidth = 248, UriSource = new Uri(person.PhotoPath) }
                }
            });
        }
        var card = new StackPanel { Width = CastPhoto };
        card.Children.Add(photo);
        card.Children.Add(new TextBlock
        {
            Text = person.Name,
            Margin = new Thickness(0, 12, 0, 0),
            FontSize = 14,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = Palette.Brush("CgTextBrush")
        });
        if (!string.IsNullOrWhiteSpace(person.Character))
        {
            card.Children.Add(new TextBlock
            {
                Text = person.Character,
                Margin = new Thickness(0, 3, 0, 0),
                FontSize = 12,
                TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = Palette.Brush("CgFaintBrush")
            });
        }
        var button = new Button
        {
            Style = (Style)Application.Current.Resources["CgCardButtonStyle"],
            UseSystemFocusVisuals = true,
            FocusVisualMargin = new Thickness(-4),
            CornerRadius = new CornerRadius(12),
            Content = card
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button,
            string.IsNullOrWhiteSpace(person.Character) ? person.Name : $"{person.Name}，{person.Character}");
        return button;
    }

    private void RenderFacts()
    {
        FactsGrid.Children.Clear();
        FactsGrid.RowDefinitions.Clear();
        FactsGrid.ColumnDefinitions.Clear();
        if (viewModel is null || viewModel.Facts.Count == 0)
        {
            FactsSection.Visibility = Visibility.Collapsed;
            return;
        }
        for (var c = 0; c < FactColumns; c++)
            FactsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var i = 0; i < viewModel.Facts.Count; i++)
        {
            if (i % FactColumns == 0)
                FactsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var cell = FactCell(viewModel.Facts[i], padded: false);
            Grid.SetRow(cell, i / FactColumns);
            Grid.SetColumn(cell, i % FactColumns);
            FactsGrid.Children.Add(cell);
        }
        FactsSection.Visibility = Visibility.Visible;
    }

    private void RenderSources()
    {
        if (viewModel is not { } model)
            return;
        SourceHint.Text = model.SourceHint ?? "";
        SourceHint.Visibility = model.SourceHint is null ? Visibility.Collapsed : Visibility.Visible;
        PlaybackSources.Visibility = model.Sources.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        var focusedKey = XamlRoot is { } root ? (FocusManager.GetFocusedElement(root) as Button)?.Tag as string : null;
        SourceCards.Children.Clear();
        foreach (var source in model.Sources)
        {
            var heading = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            heading.Children.Add(source.IsLocal
                ? new IconView { Kind = "folder", Size = 16 }
                : new FontIcon { Glyph = "\uE8F1", FontSize = 16 });
            heading.Children.Add(new TextBlock { Text = source.Label, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            var header = new Grid { ColumnSpacing = 12 };
            header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.Children.Add(heading);
            if (source.IsSelected)
            {
                var selected = new TextBlock { Text = "将播放这一份", FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(selected, 1);
                header.Children.Add(selected);
            }
            var content = new StackPanel { Spacing = 6 };
            content.Children.Add(header);
            content.Children.Add(new TextBlock
            {
                Text = source.Location, Foreground = Palette.Brush("CgSubBrush"), FontSize = 12,
                FontFamily = (FontFamily)Application.Current.Resources["CgMonoFontFamily"],
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            content.Children.Add(new TextBlock
            {
                Text = source.Specification, FontSize = 12, TextWrapping = TextWrapping.Wrap,
                Foreground = Palette.Brush(source.IsAvailable ? "CgSubBrush" : "CgDangerTextBrush")
            });
            var button = new Button
            {
                Tag = source.Key, Width = 294, Height = double.NaN, Padding = new Thickness(0),
                CornerRadius = new CornerRadius(14),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Content = new Border
                {
                    Child = content, Padding = new Thickness(14), CornerRadius = new CornerRadius(14),
                    BorderBrush = Palette.Brush(source.IsSelected ? "CgTextBrush" : "CgLineBrush"),
                    BorderThickness = new Thickness(1)
                },
                Style = (Style)Application.Current.Resources["CgButtonStyle"],
                IsEnabled = source.IsAvailable
            };
            button.Click += (_, _) =>
            {
                if (model.SelectSource(source.Key))
                    Refresh();
            };
            SourceCards.Children.Add(button);
            if (focusedKey == source.Key)
                button.Focus(FocusState.Programmatic);
        }
    }

    private void RenderFileInfo()
    {
        FileInfoGrid.Children.Clear();
        FileInfoGrid.ColumnDefinitions.Clear();
        if (viewModel is null || viewModel.FileCells.Count == 0)
        {
            FileInfoSection.Visibility = Visibility.Collapsed;
            return;
        }
        for (var i = 0; i < viewModel.FileCells.Count; i++)
        {
            FileInfoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var cell = FactCell(viewModel.FileCells[i], padded: true);
            Grid.SetColumn(cell, i);
            FileInfoGrid.Children.Add(cell);
        }
        FileInfoSection.Visibility = Visibility.Visible;
    }

    /// <summary>A 12px faint label over a 14px value; file cells sit on a 14px-radius fill.</summary>
    private static FrameworkElement FactCell(FactItem fact, bool padded)
    {
        var stack = new StackPanel { Spacing = padded ? 6 : 4 };
        stack.Children.Add(new TextBlock
        {
            Text = fact.Label,
            FontSize = 12,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = Palette.Brush("CgFaintBrush")
        });
        stack.Children.Add(new TextBlock
        {
            Text = fact.Value,
            FontSize = 14,
            LineHeight = 21.7,
            TextWrapping = TextWrapping.Wrap,
            Foreground = Palette.Brush("CgTextBrush"),
            IsTextSelectionEnabled = false
        });
        if (!padded)
            return stack;
        return new Border
        {
            Padding = new Thickness(18, 16, 18, 16),
            CornerRadius = new CornerRadius(14),
            Background = Palette.Brush("CgFill1Brush"),
            Child = stack
        };
    }

    // ---- Gamepad and actions ----

    bool IGamepadSwitchTarget.TrySwitch(int amount)
    {
        if (viewModel is null || viewModel.Kind != MediaKind.Tv || viewModel.Seasons.Count < 2)
            return false;
        if (viewModel.SwitchSeason(amount))
        {
            RenderSeasonsAndEpisodes();
            RenderButtons();
            RenderSources();
            RenderFileInfo();
            EpisodesScroll.ChangeView(0, null, null, disableAnimation: true);
        }
        return true;
    }

    bool IGamepadTarget.TryConfirm(DependencyObject focused) => false;

    bool IGamepadTarget.TryMore(DependencyObject focused)
    {
        if (viewModel?.ServerMetadataNote is not null)
            return false;
        _ = OpenRematchDialogAsync();
        return true;
    }

    private async void OnPrimaryClick(object sender, RoutedEventArgs e)
    {
        if (viewModel?.Primary is { } action)
            await ((App)Application.Current).OpenPathAsync(action.Path, XamlRoot, fromStart: action.FromStart);
    }

    private async void OnFromStartClick(object sender, RoutedEventArgs e)
    {
        if (viewModel?.FromStart is { } action)
            await ((App)Application.Current).OpenPathAsync(action.Path, XamlRoot, fromStart: true);
    }

    /// <summary>Opens the play target with the panel's "翻译" page (UX-BRW-06).</summary>
    private async void OnTranslationClick(object sender, RoutedEventArgs e)
    {
        if (viewModel?.Primary is { } action)
            await ((App)Application.Current).OpenPathAsync(action.Path, XamlRoot, openTranslationPanel: true, fromStart: action.FromStart);
    }

    private async void OnCardActivated(object? sender, WideCardItem item) =>
        await ((App)Application.Current).OpenPathAsync(item.Path, XamlRoot, fromStart: false);

    private async void OnRematchClick(object sender, RoutedEventArgs e) =>
        await OpenRematchDialogAsync();

    private async Task OpenRematchDialogAsync()
    {
        if (dialogOpen || viewModel is null || !viewModel.Exists || viewModel.ServerMetadataNote is not null)
            return;
        dialogOpen = true;
        try
        {
            var vm = new RematchViewModel(viewModel.TitleId, viewModel.Kind, viewModel.Title, metadata);
            var dialog = new RematchDialog(vm) { XamlRoot = XamlRoot, RequestedTheme = ActualTheme };
            await dialog.ShowAsync();
            if (dialog.RequestedSettings)
                ((App)Application.Current).MainWindow.Navigator.Navigate(new PageRequest(PageKey.Settings), true);
            else if (dialog.Matched)
                Refresh();
        }
        finally
        {
            dialogOpen = false;
        }
    }
}
