using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Theme;

namespace CineGloss.App.Android.Ui.Controls;

internal static class CardImageFactory
{
    public static void SetOffline(ImageView image, bool offline)
    {
        if (!offline)
        {
            image.ClearColorFilter();
            return;
        }

        using var matrix = new ColorMatrix();
        matrix.SetSaturation(0);
        using var filter = new ColorMatrixColorFilter(matrix);
        image.SetColorFilter(filter);
    }

    public static ImageView Create(Context context, string description)
    {
        var image = new ImageView(context) { ContentDescription = description };
        image.SetScaleType(ImageView.ScaleType.CenterCrop);
        return image;
    }
}

public sealed class PosterCard : FrameLayout
{
    private readonly ImageView poster;
    private readonly TextView title;
    private readonly TextView status;
    private readonly TextView score;

    public PosterCard(Context context) : base(context)
    {
        var width = Dimens.Dp(context, Dimens.PhonePosterWidth);
        LayoutParameters = new ViewGroup.LayoutParams(width, (int)MathF.Round(width * Dimens.PosterAspectHeight / Dimens.PosterAspectWidth));
        Background = ControlHelpers.Shape(context, Palette.SkeletonBase, Dimens.CardRadius);
        ClipToOutline = true;
        Elevation = Dimens.Dp(context, Dimens.Space6);

        poster = CardImageFactory.Create(context, "影片海报");
        AddView(poster, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));

        var shade = new View(context);
        shade.SetBackground(new GradientDrawable(GradientDrawable.Orientation.BottomTop,
            [Palette.PosterShade, Color.Transparent]));
        AddView(shade, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));

        title = ControlHelpers.Text(context, string.Empty, TextRole.CardTitle);
        title.SetTextColor(Palette.White);
        title.Gravity = GravityFlags.Bottom;
        title.SetShadowLayer(Dimens.Dp(context, Dimens.Space4), 0, Dimens.Dp(context, Dimens.Hairline), Palette.Black);
        title.SetPadding(Dimens.Dp(context, Dimens.Space8), 0, Dimens.Dp(context, Dimens.Space8), Dimens.Dp(context, Dimens.Space8));
        AddView(title, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));

        status = ControlHelpers.Text(context, string.Empty, TextRole.Caption);
        status.SetTextColor(Palette.Text);
        status.SetPadding(Dimens.Dp(context, Dimens.Space8), Dimens.Dp(context, Dimens.Space4),
            Dimens.Dp(context, Dimens.Space8), Dimens.Dp(context, Dimens.Space4));
        var statusParams = new FrameLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent, GravityFlags.Top | GravityFlags.Left)
        {
            LeftMargin = Dimens.Dp(context, Dimens.Space6),
            TopMargin = Dimens.Dp(context, Dimens.Space6)
        };
        AddView(status, statusParams);

        score = ControlHelpers.Text(context, string.Empty, TextRole.Caption);
        score.SetTextColor(Palette.Text);
        score.SetPadding(Dimens.Dp(context, Dimens.Space6), Dimens.Dp(context, Dimens.Space4),
            Dimens.Dp(context, Dimens.Space6), Dimens.Dp(context, Dimens.Space4));
        var scoreParams = new FrameLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent, GravityFlags.Bottom | GravityFlags.Right)
        {
            RightMargin = Dimens.Dp(context, Dimens.Space6),
            BottomMargin = Dimens.Dp(context, Dimens.Space6)
        };
        AddView(score, scoreParams);
        ContentDescription = "影片海报卡片";
        Clickable = true;
        Focusable = true;
        ControlHelpers.AddPressFeedback(this);
    }

    public void SetPoster(Drawable? drawable)
    {
        poster.SetImageDrawable(drawable);
        poster.Visibility = drawable is null ? ViewStates.Invisible : ViewStates.Visible;
    }

    public void SetTitle(string value)
    {
        title.Text = value;
        ContentDescription = $"{value}，影片海报";
    }

    public void SetTranslationStatus(string? value, Color color)
    {
        status.Text = value;
        status.Visibility = string.IsNullOrEmpty(value) ? ViewStates.Gone : ViewStates.Visible;
        status.SetTextColor(color);
        status.SetBackground(ControlHelpers.Shape(Context!, Palette.Frosted, Dimens.PillRadius));
    }

    public void SetScore(string? value)
    {
        score.Text = string.IsNullOrEmpty(value) ? string.Empty : $"★ {value}";
        score.Visibility = string.IsNullOrEmpty(value) ? ViewStates.Gone : ViewStates.Visible;
        score.SetBackground(ControlHelpers.Shape(Context!, Palette.Frosted, Dimens.PillRadius));
    }

    public void SetOffline(bool offline)
    {
        CardImageFactory.SetOffline(poster, offline);
        Alpha = offline ? 0.58f : 1f;
        var state = offline ? "离线" : "在线";
        ContentDescription = $"{title.Text}，{state}";
    }
}

public sealed class WideCard : FrameLayout
{
    private readonly ImageView image;
    private readonly TextView title;
    private readonly TextView subtitle;
    private readonly View progressTrack;
    private readonly View progressValue;

    public WideCard(Context context) : base(context)
    {
        Background = ControlHelpers.Shape(context, Palette.SkeletonBase, Dimens.CardRadius);
        ClipToOutline = true;
        image = CardImageFactory.Create(context, "影片截帧");
        AddView(image, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        title = ControlHelpers.Text(context, string.Empty, TextRole.CardTitle);
        subtitle = ControlHelpers.Text(context, string.Empty, TextRole.CardSubtitle);
        title.SetTextColor(Palette.White);
        title.SetShadowLayer(Dimens.Dp(context, Dimens.Space4), 0, Dimens.Dp(context, Dimens.Hairline), Palette.Black);
        subtitle.SetShadowLayer(Dimens.Dp(context, Dimens.Space4), 0, Dimens.Dp(context, Dimens.Hairline), Palette.Black);
        var labels = new LinearLayout(context) { Orientation = Orientation.Vertical };
        labels.AddView(title);
        labels.AddView(subtitle);
        labels.SetPadding(Dimens.Dp(context, Dimens.Space12), 0, Dimens.Dp(context, Dimens.Space12), Dimens.Dp(context, Dimens.Space14));
        AddView(labels, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent, GravityFlags.Bottom));
        progressTrack = new View(context);
        progressTrack.SetBackgroundColor(Palette.PlaybackProgressTrack);
        var trackParams = new FrameLayout.LayoutParams(LayoutParams.MatchParent, Dimens.Dp(context, Dimens.Space3), GravityFlags.Bottom)
        {
            LeftMargin = Dimens.Dp(context, Dimens.Space10),
            RightMargin = Dimens.Dp(context, Dimens.Space10),
            BottomMargin = Dimens.Dp(context, Dimens.Space8)
        };
        AddView(progressTrack, trackParams);
        progressValue = new View(context);
        progressValue.SetBackgroundColor(Palette.White);
        AddView(progressValue, new FrameLayout.LayoutParams(0, Dimens.Dp(context, Dimens.Space3), GravityFlags.Bottom | GravityFlags.Left)
        {
            LeftMargin = Dimens.Dp(context, Dimens.Space10),
            BottomMargin = Dimens.Dp(context, Dimens.Space8)
        });
        ContentDescription = "继续观看";
        Clickable = true;
        Focusable = true;
        ControlHelpers.AddPressFeedback(this);
    }

    public void SetOffline(bool offline)
    {
        CardImageFactory.SetOffline(image, offline);
        Alpha = offline ? 0.58f : 1f;
    }

    public void SetContent(Drawable? drawable, string titleText, string? subtitleText, float progress)
    {
        image.SetImageDrawable(drawable);
        title.Text = titleText;
        subtitle.Text = subtitleText;
        subtitle.Visibility = string.IsNullOrEmpty(subtitleText) ? ViewStates.Gone : ViewStates.Visible;
        ContentDescription = string.IsNullOrEmpty(subtitleText) ? titleText : $"{titleText}，{subtitleText}";
        progressValue.Post(() =>
        {
            var width = Math.Max(0, progressTrack.Width) * Math.Clamp(progress, 0, 1);
            var parameters = (FrameLayout.LayoutParams)progressValue.LayoutParameters!;
            parameters.Width = (int)MathF.Round(width);
            progressValue.LayoutParameters = parameters;
        });
    }
}

public sealed class EpisodeRow : LinearLayout
{
    private readonly ImageView thumbnail;
    private readonly TextView title;
    private readonly TextView metadata;
    private readonly TextView description;

    public EpisodeRow(Context context) : base(context)
    {
        Orientation = Orientation.Horizontal;
        SetGravity(GravityFlags.CenterVertical);
        SetPadding(Dimens.Dp(context, Dimens.Space8), Dimens.Dp(context, Dimens.Space8),
            Dimens.Dp(context, Dimens.Space8), Dimens.Dp(context, Dimens.Space8));
        Background = ControlHelpers.Shape(context, Palette.Fill, Dimens.CardRadius);
        thumbnail = CardImageFactory.Create(context, "剧集截帧");
        AddView(thumbnail, new LinearLayout.LayoutParams(Dimens.Dp(context, Dimens.EpisodeThumbnailWidth),
            (int)MathF.Round(Dimens.Dp(context, Dimens.EpisodeThumbnailWidth) / Dimens.WideCardRatio))
        {
            RightMargin = Dimens.Dp(context, Dimens.Space12)
        });
        var copy = new LinearLayout(context) { Orientation = Orientation.Vertical };
        title = ControlHelpers.Text(context, string.Empty, TextRole.BodyStrong);
        metadata = ControlHelpers.Text(context, string.Empty, TextRole.Caption);
        description = ControlHelpers.Text(context, string.Empty, TextRole.Caption);
        description.SetMaxLines(2);
        description.Ellipsize = global::Android.Text.TextUtils.TruncateAt.End;
        copy.AddView(title);
        copy.AddView(metadata);
        copy.AddView(description);
        AddView(copy, new LinearLayout.LayoutParams(0, LayoutParams.WrapContent, 1f));
        SetMinimumHeight(Dimens.Dp(context, Dimens.EpisodeRowHeight));
        Clickable = true;
        Focusable = true;
        ContentDescription = "剧集";
        ControlHelpers.AddPressFeedback(this);
    }

    public void SetContent(Drawable? drawable, string titleText, string? metadataText, string? descriptionText)
    {
        thumbnail.SetImageDrawable(drawable);
        title.Text = titleText;
        metadata.Text = metadataText;
        metadata.Visibility = string.IsNullOrEmpty(metadataText) ? ViewStates.Gone : ViewStates.Visible;
        description.Text = descriptionText;
        description.Visibility = string.IsNullOrEmpty(descriptionText) ? ViewStates.Gone : ViewStates.Visible;
        ContentDescription = string.Join("，", new[] { titleText, metadataText, descriptionText }.Where(value => !string.IsNullOrEmpty(value)));
    }
}

public sealed class EpisodeCard : FrameLayout
{
    private readonly ImageView thumbnail;
    private readonly TextView title;
    private readonly TextView description;

    public EpisodeCard(Context context) : base(context)
    {
        var width = Dimens.Dp(context, Dimens.EpisodeCardWidth);
        LayoutParameters = new ViewGroup.LayoutParams(width, (int)MathF.Round(width / Dimens.WideCardRatio) + Dimens.Dp(context, Dimens.EpisodeCardCaptionHeight));
        Background = ControlHelpers.Shape(context, Palette.Fill, Dimens.CardRadius);
        ClipToOutline = true;
        thumbnail = CardImageFactory.Create(context, "剧集截帧");
        var imageHeight = (int)MathF.Round(width / Dimens.WideCardRatio);
        AddView(thumbnail, new FrameLayout.LayoutParams(LayoutParams.MatchParent, imageHeight));
        title = ControlHelpers.Text(context, string.Empty, TextRole.CardTitle);
        description = ControlHelpers.Text(context, string.Empty, TextRole.CardSubtitle);
        description.SetMaxLines(2);
        description.Ellipsize = global::Android.Text.TextUtils.TruncateAt.End;
        var labels = new LinearLayout(context) { Orientation = Orientation.Vertical };
        labels.AddView(title);
        labels.AddView(description);
        labels.SetPadding(Dimens.Dp(context, Dimens.Space12), Dimens.Dp(context, Dimens.Space8),
            Dimens.Dp(context, Dimens.Space12), Dimens.Dp(context, Dimens.Space8));
        AddView(labels, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent, GravityFlags.Bottom));
        Clickable = true;
        Focusable = true;
        ContentDescription = "剧集卡片";
        ControlHelpers.AddPressFeedback(this);
    }

    public void SetContent(Drawable? drawable, string titleText, string? descriptionText)
    {
        thumbnail.SetImageDrawable(drawable);
        title.Text = titleText;
        description.Text = descriptionText;
        description.Visibility = string.IsNullOrEmpty(descriptionText) ? ViewStates.Gone : ViewStates.Visible;
        ContentDescription = string.IsNullOrEmpty(descriptionText) ? titleText : $"{titleText}，{descriptionText}";
    }

    public void Resize(int width)
    {
        thumbnail.LayoutParameters = new FrameLayout.LayoutParams(LayoutParams.MatchParent,
            (int)MathF.Round(width / Dimens.WideCardRatio));
    }
}

public sealed class HeroBanner : FrameLayout
{
    private readonly ImageView backdrop;
    private readonly TextView title;
    private readonly TextView subtitle;
    private readonly PillButton primaryAction;
    private readonly PillButton secondaryAction;

    public HeroBanner(Context context) : base(context)
    {
        SetBackgroundColor(Palette.Background);
        backdrop = CardImageFactory.Create(context, "影片剧照");
        AddView(backdrop, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        var shade = new View(context);
        shade.SetBackground(new GradientDrawable(GradientDrawable.Orientation.BottomTop,
            [Palette.HeroShade, Palette.HeroMidShade, Color.Transparent]));
        AddView(shade, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        var content = new LinearLayout(context) { Orientation = Orientation.Vertical };
        content.SetPadding(Dimens.Dp(context, Dimens.Space20), Dimens.Dp(context, Dimens.Space20),
            Dimens.Dp(context, Dimens.Space20), Dimens.Dp(context, Dimens.Space20));
        title = ControlHelpers.Text(context, string.Empty, TextRole.HeroTitle);
        subtitle = ControlHelpers.Text(context, string.Empty, TextRole.Caption);
        primaryAction = new PillButton(context);
        secondaryAction = new PillButton(context) { Tone = ButtonTone.Secondary };
        var actions = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        actions.AddView(primaryAction);
        actions.AddView(secondaryAction, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
        {
            LeftMargin = Dimens.Dp(context, Dimens.Space8)
        });
        content.AddView(title);
        content.AddView(subtitle);
        content.AddView(actions);
        AddView(content, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent, GravityFlags.Bottom));
        ContentDescription = "首页影片大图";
    }

    public PillButton PrimaryAction => primaryAction;
    public PillButton SecondaryAction => secondaryAction;

    public void SetBackdrop(Drawable? drawable) => backdrop.SetImageDrawable(drawable);

    public void SetOffline(bool offline) => CardImageFactory.SetOffline(backdrop, offline);

    public void SetContent(Drawable? image, string titleText, string? subtitleText)
    {
        backdrop.SetImageDrawable(image);
        title.Text = titleText;
        subtitle.Text = subtitleText;
        subtitle.Visibility = string.IsNullOrEmpty(subtitleText) ? ViewStates.Gone : ViewStates.Visible;
        ContentDescription = $"{titleText}，首页影片大图";
    }
}
