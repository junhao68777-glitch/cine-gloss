using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Shell;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Images;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Library;
using CineGloss.Presentation.Library;

namespace CineGloss.App.Android.Pages.Detail;

internal sealed class TitleDetailPage : ScrollView, IBrowserPage
{
    private readonly TitleDetailViewModel model;
    private readonly BitmapLoader images;
    private readonly Action back;
    private readonly Action<string, bool> play;
    private readonly LinearLayout content;
    private CancellationTokenSource? imageRequests;
    private int width;
    private int safeTop;
    private bool tablet;

    public TitleDetailPage(Context context, TitleDetailViewModel model, BitmapLoader images,
        Action back, Action<string, bool> play) : base(context)
    {
        this.model = model;
        this.images = images;
        this.back = back;
        this.play = play;
        content = new LinearLayout(context) { Orientation = Orientation.Vertical };
        FillViewport = true;
        AddView(content);
    }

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
        Render();
    }

    public void Release()
    {
        imageRequests?.Cancel();
        imageRequests?.Dispose();
        imageRequests = null;
    }

    private void Render()
    {
        Release();
        imageRequests = new CancellationTokenSource();
        var scrollPosition = ScrollY;
        content.RemoveAllViews();
        AddHero();
        if (model.Exists)
        {
            var body = NewSection();
            if (!tablet)
            {
                body.AddView(PlayButton(model.PrimaryLabel, model.Primary, ButtonTone.Primary),
                    new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
                if (model.FromStart is { } fromStart)
                    body.AddView(PlayButton("从头播放", fromStart, ButtonTone.Secondary));
            }
            if (model.Overview is { Length: > 0 } overview)
            {
                AddHeading(body, "简介");
                body.AddView(ControlHelpers.Text(Context!, overview, TextRole.Body));
            }
            if (model.Kind == MediaKind.Tv)
                AddEpisodes(body);
            AddSources(body);
            content.AddView(body);
        }
        if (scrollPosition > 0)
            Post(() => ScrollTo(0, scrollPosition));
    }

    private void AddHero()
    {
        var context = Context!;
        var wide = context.Resources?.Configuration?.Orientation == global::Android.Content.Res.Orientation.Landscape;
        var height = Dimens.Dp(context, !tablet ? Dimens.PhoneDetailHeroHeight :
            wide ? Dimens.TabletLandscapeDetailHeroHeight : Dimens.TabletPortraitDetailHeroHeight);
        var hero = new HeroBanner(context);
        var metadata = string.Join(" · ", (new[] { model.OriginalTitle }).OfType<string>()
            .Concat(model.Meta).Concat(model.SpecTags.Select(tag => tag.Text)));
        hero.SetContent(null, model.Exists ? model.Title : "影片已从媒体库移除", metadata);
        hero.SetOffline(model.Sources.Count > 0 && model.Sources.All(source => !source.IsAvailable));
        hero.PrimaryAction.Label = model.PrimaryLabel;
        hero.PrimaryAction.Visibility = tablet && model.Exists ? ViewStates.Visible : ViewStates.Gone;
        hero.PrimaryAction.SetButtonEnabled(model.Primary is not null);
        hero.PrimaryAction.Click += (_, _) => Play(model.Primary);
        hero.SecondaryAction.Label = "从头播放";
        hero.SecondaryAction.Visibility = tablet && model.FromStart is not null ? ViewStates.Visible : ViewStates.Gone;
        hero.SecondaryAction.Click += (_, _) => Play(model.FromStart);

        var header = new FrameLayout(context);
        header.AddView(hero, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        var returnButton = new IconButton(context);
        returnButton.SetBackdrop(true);
        returnButton.SetIcon(Resource.Drawable.ic_back, "返回");
        returnButton.Click += (_, _) => back();
        header.AddView(returnButton, new FrameLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent,
            GravityFlags.Top | GravityFlags.Start)
        {
            TopMargin = safeTop + Dimens.Dp(context, Dimens.Space4),
            LeftMargin = Dimens.Dp(context, Dimens.Space8)
        });
        content.AddView(header, new LinearLayout.LayoutParams(LayoutParams.MatchParent, height));
        _ = images.BindAsync(model.BackdropPath ?? model.PosterPath, BrowseViews.Width(context, width),
            height, hero.SetBackdrop, imageRequests!.Token);
    }

    private void AddEpisodes(LinearLayout body)
    {
        AddHeading(body, "剧集");
        var seasons = model.Seasons;
        if (seasons.Count > 1)
        {
            var horizontal = new HorizontalScrollView(Context!) { HorizontalScrollBarEnabled = false };
            var choices = new SegmentedControl(Context!);
            var selected = Array.IndexOf(seasons.ToArray(), model.SelectedSeason ?? seasons[0]);
            choices.SetOptions(seasons.Select(season => season == 0 ? "特别篇" : $"第 {season} 季").ToArray(), Math.Max(0, selected));
            choices.SelectionChanged += (_, choice) =>
            {
                if (model.SelectSeason(seasons[choice]))
                    Render();
            };
            horizontal.AddView(choices);
            body.AddView(horizontal);
        }

        if (tablet)
        {
            AddEpisodeCards(body);
            return;
        }
        foreach (var episode in model.Episodes)
        {
            var row = new EpisodeRow(Context!);
            row.SetContent(null, episode.Title, episode.Detail, episode.Overview);
            AttachEpisodeAction(row, episode);
            AddSpaced(body, row);
            var thumbnail = Dimens.Dp(Context!, Dimens.EpisodeThumbnailWidth);
            _ = images.BindAsync(episode.ImagePath, thumbnail, (int)(thumbnail / Dimens.WideCardRatio),
                image => row.SetContent(image, episode.Title, episode.Detail, episode.Overview), imageRequests!.Token);
        }
    }

    private void AddEpisodeCards(LinearLayout body)
    {
        var context = Context!;
        var columns = context.Resources?.Configuration?.Orientation == global::Android.Content.Res.Orientation.Landscape ? 3 : 2;
        var gap = Dimens.Dp(context, Dimens.Space12);
        var availableWidth = BrowseViews.Width(context, width) - Dimens.Dp(context, Dimens.TabletPageMargin) * 2;
        var cardWidth = Math.Max(1, (availableWidth - (columns - 1) * gap) / columns);
        foreach (var items in model.Episodes.Chunk(columns))
        {
            var row = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            foreach (var episode in items)
            {
                var card = new EpisodeCard(context);
                var thumbnail = (int)(cardWidth / Dimens.WideCardRatio);
                card.Resize(cardWidth);
                card.SetContent(null, episode.Title, string.Join(" · ", new[] { episode.Detail, episode.Overview }.OfType<string>()));
                AttachEpisodeAction(card, episode);
                row.AddView(card, new LinearLayout.LayoutParams(cardWidth, LayoutParams.WrapContent)
                {
                    RightMargin = row.ChildCount < items.Length - 1 ? gap : 0
                });
                _ = images.BindAsync(episode.ImagePath, cardWidth, thumbnail,
                    image => card.SetContent(image, episode.Title, string.Join(" · ", new[] { episode.Detail, episode.Overview }.OfType<string>())),
                    imageRequests!.Token);
            }
            AddSpaced(body, row);
        }
    }

    private void AttachEpisodeAction(View row, WideCardItem episode)
    {
        row.Enabled = !episode.IsOffline;
        row.Alpha = episode.IsOffline ? 0.58f : 1f;
        row.Click += (_, _) => play(episode.Path, false);
    }

    private void AddSources(LinearLayout body)
    {
        if (model.Sources.Count == 0)
            return;
        AddHeading(body, "来源");
        foreach (var source in model.Sources)
        {
            var row = new ListRow(Context!)
            {
                Enabled = source.IsAvailable,
                Clickable = true,
                Focusable = true,
                Selected = source.IsSelected
            };
            row.SetContent(source.Label, source.IsAvailable ? $"{source.Location} · {source.Specification}" : "服务器离线");
            row.SetLeadingIcon(Resource.Drawable.ic_server, "来源");
            row.Alpha = source.IsAvailable ? 1 : 0.58f;
            row.Click += (_, _) =>
            {
                if (model.SelectSource(source.Key))
                    Render();
            };
            AddSpaced(body, row);
        }
    }

    private void AddHeading(LinearLayout body, string title)
    {
        var heading = new SectionHeader(Context!);
        heading.SetContent(title);
        AddSpaced(body, heading);
    }

    private void AddSpaced(LinearLayout row, View child) =>
        row.AddView(child, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(Context!, Dimens.Space12)
        });

    private LinearLayout NewSection()
    {
        var body = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
        var margin = Dimens.Dp(Context!, tablet ? Dimens.TabletPageMargin : Dimens.PhonePageMargin);
        body.SetPadding(margin, Dimens.Dp(Context!, Dimens.Space16), margin, margin);
        return body;
    }

    private PillButton PlayButton(string title, PlayAction? action, ButtonTone tone)
    {
        var button = new PillButton(Context!) { Label = title, Tone = tone };
        button.SetButtonEnabled(action is not null);
        button.Click += (_, _) => Play(action);
        return button;
    }

    private void Play(PlayAction? action)
    {
        if (action is not null)
            play(action.Path, action.FromStart);
    }
}
