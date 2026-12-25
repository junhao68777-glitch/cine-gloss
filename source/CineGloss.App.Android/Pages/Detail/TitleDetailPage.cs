using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Shell;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Images;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Navigation;

namespace CineGloss.App.Android.Pages.Detail;

internal sealed class TitleDetailPage : ScrollView, IBrowserPage
{
    private readonly TitleDetailViewModel model;
    private readonly BitmapLoader images;
    private readonly Action<string, bool> play;
    private readonly Action<string, string?> openTranslation;
    private readonly Action<long, MediaKind, string> openRematch;
    private readonly LinearLayout content;
    private DotLabel? statusPill;
    private readonly List<(string MediaId, View Card)> episodeBindings = [];
    private readonly ScrollTracker tracker = new();
    private int? restoredSeason;
    private CancellationTokenSource? imageRequests;
    private int width;
    private int safeTop;
    private bool tablet;

    public TitleDetailPage(Context context, TitleDetailViewModel model, BitmapLoader images,
        Action<string, bool> play, Action<string, string?> openTranslation,
        Action<long, MediaKind, string> openRematch) : base(context)
    {
        this.model = model;
        this.images = images;
        this.play = play;
        this.openTranslation = openTranslation;
        this.openRematch = openRematch;
        content = new LinearLayout(context) { Orientation = Orientation.Vertical };
        FillViewport = true;
        VerticalScrollBarEnabled = false;
        AddView(content);
        tracker.Attach(this);
        ScrollChange += (_, _) => Scrolled?.Invoke(this, EventArgs.Empty);
    }

    public int ScrollOffset => ScrollY;
    public event EventHandler? Scrolled;

    public PageState Capture() => new() { Position = tracker.Position, Season = model.SelectedSeason };

    public void Restore(PageState state)
    {
        tracker.Position = state.Position;
        restoredSeason = state.Season;
    }

    private bool Landscape => Resources?.Configuration?.Orientation == global::Android.Content.Res.Orientation.Landscape;
    private int PageMargin => Dp(tablet ? Dimens.TabletPageMargin : Dimens.PhonePageMargin);
    private int BodyWidth => Math.Max(1, BrowseViews.Width(Context!, width) - PageMargin * 2);
    private bool Offline => model.Sources.Count > 0 && model.Sources.All(source => !source.IsAvailable);

    public void SetViewport(int width, bool tablet, int topInset)
    {
        if (this.width == width && this.tablet == tablet && safeTop == topInset)
            return;
        this.width = width;
        this.tablet = tablet;
        safeTop = topInset;
        if (IsAttachedToWindow)
            Render();
    }

    public void Reload()
    {
        model.Reload();
        if (restoredSeason is { } season)
        {
            model.SelectSeason(season);
            restoredSeason = null;
        }
        Render();
    }

    public void RefreshStatus()
    {
        var oldEpisodes = model.Episodes.Select(e => e.MediaId).ToArray();
        var oldFiles = model.Files.Select(file => file.MediaId).ToArray();
        var oldPrimary = model.Primary?.MediaId;
        model.Reload();

        if (!oldEpisodes.SequenceEqual(model.Episodes.Select(e => e.MediaId)) ||
            !oldFiles.SequenceEqual(model.Files.Select(file => file.MediaId)) ||
            !string.Equals(oldPrimary, model.Primary?.MediaId, StringComparison.Ordinal))
        {
            Render();
            return;
        }

        if (statusPill is not null)
        {
            statusPill.Update(model.TranslationLabel, ToneColor(model.TranslationTone));
            var canOpen = model.Primary is not null && !Offline;
            statusPill.Enabled = canOpen;
            statusPill.Clickable = canOpen;
            statusPill.Alpha = canOpen ? 1f : 0.45f;
        }

        var map = model.Episodes.Concat(model.Files).ToDictionary(e => e.MediaId, StringComparer.Ordinal);
        foreach (var (id, view) in episodeBindings)
        {
            if (!map.TryGetValue(id, out var ep))
                continue;
            if (view is EpisodeRow row)
                row.SetBadge(ep.Status);
            else if (view is EpisodeCard card)
                card.SetBadge(ep.Status);
        }
    }

    private static global::Android.Graphics.Color ToneColor(StatusTone tone) => tone switch
    {
        StatusTone.Success => Palette.Success,
        StatusTone.Accent => Palette.Accent,
        StatusTone.Warning => Palette.Warning,
        _ => Palette.FaintText
    };

    public void Release()
    {
        imageRequests?.Cancel();
        imageRequests?.Dispose();
        imageRequests = null;
    }

    private void Render()
    {
        Release();
        episodeBindings.Clear();
        statusPill = null;
        imageRequests = new CancellationTokenSource();
        tracker.Clear();
        content.RemoveAllViews();
        AddBackdrop();

        var body = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
        body.SetPadding(PageMargin, 0, PageMargin, Dp(tablet ? Dimens.Space40 : Dimens.Space30));
        content.AddView(body, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = -Dp(tablet ? Dimens.TabletDetailOverlap : Dimens.PhoneDetailOverlap)
        });
        AddTitle(body);
        AddMovieFiles(body);
        if (model.Kind == MediaKind.Tv && model.Exists)
            AddEpisodes(body);
        AddCast(body);
        AddFacts(body);
        AddSources(body);
        AddFileCells(body);
        AddMetadataCredit(body);
        tracker.Restore();
    }

    private void AddBackdrop()
    {
        var context = Context!;
        var height = Dp(!tablet ? Dimens.PhoneDetailHeroHeight :
            Landscape ? Dimens.TabletLandscapeDetailHeroHeight : Dimens.TabletPortraitDetailHeroHeight);
        var backdrop = new DetailBackdrop(context);
        backdrop.SetOffline(Offline);
        content.AddView(backdrop, new LinearLayout.LayoutParams(LayoutParams.MatchParent, height));
        _ = images.BindAsync(model.BackdropPath ?? model.PosterPath, BrowseViews.Width(context, width),
            height, backdrop.SetImage, imageRequests!.Token);
    }

    private void AddTitle(LinearLayout body)
    {
        var context = Context!;
        var copy = new LinearLayout(context) { Orientation = Orientation.Vertical };
        body.AddView(copy, new LinearLayout.LayoutParams(tablet ? Math.Min(BodyWidth, Dp(Dimens.TabletDetailCopyWidth))
            : LayoutParams.MatchParent, LayoutParams.WrapContent));
        tracker.Add("title", copy);
        copy.AddView(ControlHelpers.Text(context, model.Exists ? model.Title : "影片已从媒体库移除", TextRole.DetailTitle, tablet));
        if (!model.Exists)
            return;
        if (!string.IsNullOrWhiteSpace(model.OriginalTitle))
            AddSpaced(copy, ControlHelpers.Text(context, model.OriginalTitle, TextRole.Meta), Dimens.Space2);
        copy.AddView(ControlHelpers.Text(context, string.Join(" · ", model.Meta), TextRole.Meta));
        if (model.SpecTags.Count > 0)
        {
            var chips = new WrappingRow(context, Dimens.Space6);
            foreach (var tag in model.SpecTags)
                chips.AddView(new OutlineChip(context, tag.Text));
            AddSpaced(copy, chips, Dimens.Space10);
        }

        var actions = new WrappingRow(context, Dimens.Space10);
        var main = PlayButton(Offline ? "服务器离线" : model.PrimaryLabel, model.Primary,
            Offline ? ButtonTone.Secondary : ButtonTone.Primary);
        main.SetIcon(Offline ? Resource.Drawable.ic_wifioff : Resource.Drawable.ic_play);
        if (tablet)
            actions.AddView(main);
        else
            AddSpaced(copy, main, Dimens.Space16);
        actions.AddView(PlayButton("从头播放", model.FromStart, ButtonTone.Secondary));
        var status = new DotLabel(context, model.TranslationLabel, ToneColor(model.TranslationTone), TextRole.Button);
        status.SetPill();
        var canOpenTranslation = model.Primary is not null && !Offline;
        status.Clickable = canOpenTranslation;
        status.Focusable = canOpenTranslation;
        status.Enabled = canOpenTranslation;
        status.Alpha = canOpenTranslation ? 1f : 0.45f;
        if (canOpenTranslation)
            ControlHelpers.AddPressFeedback(status);
        status.Click += (_, _) =>
        {
            if (model.Primary is { } primary && !Offline)
                openTranslation(primary.MediaId, null);
        };
        statusPill = status;
        actions.AddView(status);
        if (string.IsNullOrWhiteSpace(model.ServerMetadataNote))
        {
            var rematch = new PillButton(context) { Label = model.RematchLabel, Tone = ButtonTone.Secondary };
            rematch.Click += (_, _) => openRematch(model.TitleId, model.Kind, model.OriginalTitle ?? model.Title);
            actions.AddView(rematch);
        }
        AddSpaced(copy, actions, tablet ? Dimens.Space16 : Dimens.Space10);
        if (!string.IsNullOrWhiteSpace(model.ServerMetadataNote))
            AddSpaced(copy, ControlHelpers.Text(context, model.ServerMetadataNote, TextRole.FaintCaption), Dimens.Space10);
        if (!string.IsNullOrWhiteSpace(model.Overview))
            AddSpaced(copy, ControlHelpers.Text(context, model.Overview, TextRole.Overview), Dimens.Space16);
    }

    private void AddEpisodes(LinearLayout body)
    {
        var context = Context!;
        var heading = new LinearLayout(context);
        heading.SetGravity(GravityFlags.CenterVertical);
        heading.AddView(ControlHelpers.Text(context, "剧集", TextRole.SectionTitle));
        var seasons = model.Seasons;
        if (seasons.Count > 0)
        {
            var horizontal = new HorizontalScrollView(context) { HorizontalScrollBarEnabled = false, FillViewport = true };
            var choices = new SegmentedControl(context);
            var selected = Array.IndexOf(seasons.ToArray(), model.SelectedSeason ?? seasons[0]);
            choices.SetOptions(seasons.Select(season => season == 0 ? "特别篇" : $"第 {season} 季").ToArray(), Math.Max(0, selected));
            choices.SelectionChanged += (_, choice) =>
            {
                if (model.SelectSeason(seasons[choice]))
                    Render();
            };
            var rail = new LinearLayout(context);
            rail.SetGravity(GravityFlags.End);
            rail.AddView(choices);
            horizontal.AddView(rail);
            heading.AddView(horizontal, new LinearLayout.LayoutParams(0, LayoutParams.WrapContent, 1f)
            {
                LeftMargin = Dp(Dimens.Space10)
            });
        }

        AddSpaced(body, heading, Dimens.Space28, Dimens.Space12);
        tracker.Add("episodes", heading);
        AddVideos(body, model.Episodes);
    }

    private void AddMovieFiles(LinearLayout body)
    {
        if (model.Files.Count == 0)
            return;
        AddHeading(body, "files", "视频文件");
        AddVideos(body, model.Files);
    }

    private void AddVideos(LinearLayout body, IReadOnlyList<WideCardItem> videos)
    {
        var context = Context!;
        if (tablet)
            AddVideoCards(body, videos);
        else
            foreach (var episode in videos)
            {
                var row = new EpisodeRow(context);
                var thumbnail = Dp(Dimens.EpisodeThumbnailWidth);
                row.SetBadge(episode.Status);
                row.SetOffline(episode.IsOffline);
                AttachEpisodeAction(row, episode);
                episodeBindings.Add((episode.MediaId, row));
                tracker.Add($"episode:{episode.MediaId}", row);
                body.AddView(row, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
                row.SetContent(null, episode.Title, episode.Detail, episode.Overview, (float)episode.Progress);
                _ = images.BindAsync(episode.ImagePath, thumbnail, (int)MathF.Round(thumbnail / Dimens.WideCardRatio),
                    image => row.SetContent(image, episode.Title, episode.Detail, episode.Overview, (float)episode.Progress),
                    imageRequests!.Token);
            }
    }

    private void AddVideoCards(LinearLayout body, IReadOnlyList<WideCardItem> videos)
    {
        var context = Context!;
        var columns = Landscape ? 3 : 2;
        var gap = Dp(Dimens.Space18);
        var cardWidth = Math.Max(1, (BodyWidth - (columns - 1) * gap) / columns);
        var thumbnail = (int)MathF.Round(cardWidth / Dimens.WideCardRatio);
        var rows = videos.Chunk(columns).ToArray();
        for (var index = 0; index < rows.Length; index++)
        {
            var row = new LinearLayout(context);
            foreach (var episode in rows[index])
            {
                var card = new EpisodeCard(context);
                card.Resize(cardWidth);
                card.SetContent(null, episode.Title, episode.Detail, episode.Overview, (float)episode.Progress);
                card.SetOffline(episode.IsOffline);
                card.SetBadge(episode.Status);
                AttachEpisodeAction(card, episode);
                episodeBindings.Add((episode.MediaId, card));
                tracker.Add($"episode:{episode.MediaId}", card);
                row.AddView(card, new LinearLayout.LayoutParams(cardWidth, LayoutParams.WrapContent)
                {
                    LeftMargin = row.ChildCount == 0 ? 0 : gap
                });
                _ = images.BindAsync(episode.ImagePath, cardWidth, thumbnail,
                    image => card.SetContent(image, episode.Title, episode.Detail, episode.Overview, (float)episode.Progress),
                    imageRequests!.Token);
            }
            AddSpaced(body, row, index == 0 ? 0 : Dimens.Space22);
        }
    }

    private void AttachEpisodeAction(View row, WideCardItem episode)
    {
        row.Click += (_, _) => play(episode.Path, false);
    }

    private void AddCast(LinearLayout body)
    {
        if (model.Cast.Count == 0)
            return;
        var context = Context!;
        AddHeading(body, "cast", "演员");
        var strip = new LinearLayout(context);
        var width = Dp(Dimens.CastCardWidth);
        var avatar = Dp(Dimens.CastAvatarSize);
        foreach (var cast in model.Cast)
        {
            var card = new CastCard(context, cast);
            strip.AddView(card, new LinearLayout.LayoutParams(width, LayoutParams.WrapContent)
            {
                LeftMargin = strip.ChildCount == 0 ? 0 : Dp(Dimens.Space14)
            });
            _ = images.BindAsync(cast.PhotoPath, avatar, avatar, card.SetPhoto, imageRequests!.Token);
        }
        // The strip scrolls to the screen edges while its first card stays on the page margin.
        var scroll = new HorizontalScrollView(context) { HorizontalScrollBarEnabled = false };
        scroll.SetClipToPadding(false);
        scroll.SetPadding(PageMargin, 0, PageMargin, 0);
        scroll.AddView(strip);
        body.SetClipToPadding(false);
        body.AddView(scroll, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            LeftMargin = -PageMargin,
            RightMargin = -PageMargin
        });
    }

    private void AddFacts(LinearLayout body)
    {
        if (model.Kind != MediaKind.Movie || model.Facts.Count == 0)
            return;
        AddHeading(body, "facts", "资料");
        AddSpaced(body, new FactGrid(Context!, model.Facts, tablet ? 4 : 2), 0);
    }

    private void AddFileCells(LinearLayout body)
    {
        if (model.FileCells.Count == 0)
            return;
        var context = Context!;
        AddHeading(body, "file-cells", "文件");
        var gap = Dp(Dimens.Space10);
        if (!tablet)
        {
            foreach (var cell in model.FileCells)
                AddSpaced(body, new FileCell(context, cell), 0, Dimens.Space10);
            return;
        }
        var row = new LinearLayout(context);
        foreach (var cell in model.FileCells)
            row.AddView(new FileCell(context, cell), new LinearLayout.LayoutParams(0, LayoutParams.MatchParent, 1f)
            {
                LeftMargin = row.ChildCount == 0 ? 0 : gap
            });
        AddSpaced(body, row, 0);
    }

    private void AddMetadataCredit(LinearLayout body)
    {
        var credit = model.MetadataServerName is { } server ? $"片名、简介、演员和图片来自服务器‘{server}’"
            : model.UsesTmdb ? "片名、简介、演员和图片来自 TMDB（本产品使用 TMDB API，但未获 TMDB 认可或认证）"
            : null;
        if (credit is not null)
            AddSpaced(body, ControlHelpers.Text(Context!, credit, TextRole.FaintCaption), Dimens.Space16);
    }

    private void AddHeading(LinearLayout body, string key, string title)
    {
        var heading = ControlHelpers.Text(Context!, title, TextRole.SectionTitle);
        AddSpaced(body, heading, Dimens.Space28, Dimens.Space12);
        tracker.Add(key, heading);
    }

    private void AddSources(LinearLayout body)
    {
        if (model.Sources.Count == 0)
            return;
        var context = Context!;
        AddHeading(body, "sources", "来源");
        var gap = Dp(Dimens.Space10);
        var columns = tablet ? 2 : 1;
        var cardWidth = (BodyWidth - (columns - 1) * gap) / columns;
        foreach (var items in model.Sources.Chunk(columns))
        {
            var row = new LinearLayout(context);
            foreach (var source in items)
            {
                var card = new DetailSourceCard(context, source.Label, source.Location, source.Specification,
                    source.IsLocal, source.IsSelected, source.IsAvailable);
                card.Click += (_, _) =>
                {
                    if (model.SelectSource(source.Key))
                        Render();
                };
                row.AddView(card, new LinearLayout.LayoutParams(cardWidth, LayoutParams.MatchParent)
                {
                    LeftMargin = row.ChildCount == 0 ? 0 : gap
                });
            }
            AddSpaced(body, row, 0, Dimens.Space10);
        }
    }

    private void AddSpaced(LinearLayout row, View child, float top, float bottom = 0) =>
        row.AddView(child, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dp(top), BottomMargin = Dp(bottom)
        });

    private PillButton PlayButton(string title, PlayAction? action, ButtonTone tone)
    {
        var button = new PillButton(Context!) { Label = title, Tone = tone };
        button.SetButtonEnabled(action is not null && !Offline);
        button.Click += (_, _) =>
        {
            if (action is not null)
                play(action.Path, action.FromStart);
        };
        return button;
    }

    private int Dp(float value) => Dimens.Dp(Context!, value);
}
