using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Text;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Library;

namespace CineGloss.App.Android.Ui.Controls;

public sealed class StatusBadge : LinearLayout
{
    private readonly TextView label;
    private readonly View dot;
    private readonly ImageView icon;

    public StatusBadge(Context context) : base(context)
    {
        SetGravity(GravityFlags.CenterVertical);
        var inset = Dimens.Dp(context, Dimens.BadgeInset);
        SetPadding(inset, 0, inset, 0);
        SetMinimumHeight(Dimens.Dp(context, Dimens.TagHeight));
        Background = ControlHelpers.Shape(context, Palette.ImageBadge, Dimens.PillRadius);
        dot = new View(context);
        icon = new ImageView(context);
        icon.SetImageResource(Resource.Drawable.ic_wifioff);
        icon.SetColorFilter(Palette.Text);
        var dotSize = Dimens.Dp(context, Dimens.StatusDot);
        var iconSize = Dimens.Dp(context, Dimens.Space12);
        AddView(dot, new LayoutParams(dotSize, dotSize));
        AddView(icon, new LayoutParams(iconSize, iconSize));
        label = ControlHelpers.Text(context, string.Empty, TextRole.Badge);
        AddView(label, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
        {
            LeftMargin = Dimens.Dp(context, Dimens.Space6)
        });
        Visibility = ViewStates.Gone;
    }

    public void SetTranslation(StatusTag? tag)
    {
        Visibility = tag is null ? ViewStates.Gone : ViewStates.Visible;
        label.Text = tag?.Text;
        dot.Visibility = ViewStates.Visible;
        icon.Visibility = ViewStates.Gone;
        var color = tag?.Tone switch
        {
            StatusTone.Success => Palette.Success,
            StatusTone.Accent => Palette.Accent,
            StatusTone.Warning => Palette.Warning,
            _ => Palette.FaintText,
        };
        dot.Background = ControlHelpers.Shape(Context!, color, Dimens.PillRadius);
    }

    public void SetOffline()
    {
        Visibility = ViewStates.Visible;
        dot.Visibility = ViewStates.Gone;
        icon.Visibility = ViewStates.Visible;
        label.Text = "离线";
    }
}

internal class Artwork : FrameLayout
{
    private readonly ImageView image;
    private readonly View shade;
    private readonly Color shadeColor;

    public Artwork(Context context, string description, float radius, Color shadeColor) : base(context)
    {
        this.shadeColor = shadeColor;
        Background = ControlHelpers.Shape(context, Palette.SkeletonBase, radius);
        ClipToOutline = radius > 0;
        image = new ImageView(context) { ContentDescription = description };
        image.SetScaleType(ImageView.ScaleType.CenterCrop);
        AddView(image, new LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        shade = new View(context);
        AddView(shade, new LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
    }

    public void SetImage(Drawable? drawable) => image.SetImageDrawable(drawable);

    public void SetOffline(bool value)
    {
        if (value)
        {
            using var matrix = new ColorMatrix();
            matrix.SetSaturation(0);
            using var filter = new ColorMatrixColorFilter(matrix);
            image.SetColorFilter(filter);
        }
        else
        {
            image.ClearColorFilter();
        }
        shade.SetBackgroundColor(value ? shadeColor : Color.Transparent);
    }
}

internal sealed class CardArtwork : Artwork
{
    private readonly StatusBadge badge;
    private StatusTag? translation;
    private bool offline;

    public CardArtwork(Context context, string description, float radius)
        : base(context, description, radius, Palette.OfflineImage)
    {
        badge = new StatusBadge(context);
        AddView(badge, new LayoutParams(LayoutParams.WrapContent, Dimens.Dp(context, Dimens.TagHeight),
            GravityFlags.Top | GravityFlags.Left)
        {
            LeftMargin = Dimens.Dp(context, Dimens.Space8),
            TopMargin = Dimens.Dp(context, Dimens.Space8)
        });
    }

    public void AddProgress(View progress, float side, float bottom)
    {
        AddView(progress, new LayoutParams(LayoutParams.MatchParent, Dimens.Dp(Context!, Dimens.Space3), GravityFlags.Bottom)
        {
            LeftMargin = Dimens.Dp(Context!, side),
            RightMargin = Dimens.Dp(Context!, side),
            BottomMargin = Dimens.Dp(Context!, bottom)
        });
    }

    public void SetBadge(StatusTag? tag)
    {
        translation = tag;
        UpdateBadge();
    }

    public new void SetOffline(bool value)
    {
        base.SetOffline(value);
        offline = value;
        UpdateBadge();
    }

    private void UpdateBadge()
    {
        if (offline)
            badge.SetOffline();
        else
            badge.SetTranslation(translation);
    }
}

internal sealed class CardProgress(Context context) : View(context)
{
    private readonly Paint paint = new(PaintFlags.AntiAlias);
    private float progress;

    public void SetProgress(float value)
    {
        progress = Math.Clamp(value, 0, 1);
        Visibility = progress > 0 ? ViewStates.Visible : ViewStates.Gone;
        Invalidate();
    }

    protected override void OnDraw(Canvas canvas)
    {
        var radius = Dimens.Dp(Context!, Dimens.Space3);
        paint.Color = Palette.FillSelected;
        canvas.DrawRoundRect(0, 0, Width, Height, radius, radius, paint);
        paint.Color = Palette.White;
        canvas.DrawRoundRect(0, 0, Width * progress, Height, radius, radius, paint);
    }
}

public sealed class PosterCard : LinearLayout
{
    private readonly CardArtwork artwork;
    private readonly TextView placeholder;
    private readonly TextView title;
    private readonly TextView subtitle;
    private readonly TextView score;
    private bool offline;

    public PosterCard(Context context) : base(context)
    {
        Orientation = Orientation.Vertical;
        artwork = new CardArtwork(context, "影片海报", Dimens.CardRadius);
        var width = Dimens.Dp(context, Dimens.PhonePosterWidth);
        AddView(artwork, new LayoutParams(LayoutParams.MatchParent, ImageHeight(width)));
        placeholder = ControlHelpers.Text(context, string.Empty, TextRole.PosterPlaceholder);
        placeholder.Gravity = GravityFlags.Center;
        placeholder.SetMaxLines(3);
        placeholder.Ellipsize = TextUtils.TruncateAt.End;
        var pad = Dimens.Dp(context, Dimens.Space10);
        placeholder.SetPadding(pad, 0, pad, 0);
        artwork.AddView(placeholder, 2, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        score = ControlHelpers.Text(context, string.Empty, TextRole.Score);
        score.Background = ControlHelpers.Shape(context, Palette.ImageBadge, Dimens.PillRadius);
        var scoreX = Dimens.Dp(context, Dimens.StatusDot);
        var scoreY = Dimens.Dp(context, Dimens.Space2);
        score.SetPadding(scoreX, scoreY, scoreX, scoreY);
        artwork.AddView(score, new FrameLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent,
            GravityFlags.Bottom | GravityFlags.Right)
        {
            RightMargin = Dimens.Dp(context, Dimens.Space6),
            BottomMargin = Dimens.Dp(context, Dimens.Space6)
        });
        title = ControlHelpers.Text(context, string.Empty, TextRole.PosterCaption);
        title.SetSingleLine();
        title.Ellipsize = TextUtils.TruncateAt.End;
        AddView(title, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, Dimens.Space8)
        });
        subtitle = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
        subtitle.SetSingleLine();
        subtitle.Ellipsize = TextUtils.TruncateAt.End;
        AddView(subtitle, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
        LayoutParameters = new LayoutParams(width, LayoutParams.WrapContent);
        Clickable = true;
        Focusable = true;
        ControlHelpers.AddPressFeedback(this);
        SetScore(null);
    }

    private static int ImageHeight(int width) => (int)MathF.Round(width * Dimens.PosterAspectHeight / Dimens.PosterAspectWidth);

    public void SetImageWidth(int px) => artwork.LayoutParameters = new LayoutParams(LayoutParams.MatchParent, ImageHeight(px));

    public void SetPoster(Drawable? drawable)
    {
        artwork.SetImage(drawable);
        placeholder.Visibility = drawable is null ? ViewStates.Visible : ViewStates.Gone;
    }

    public void SetContent(string titleText, string? subtitleText)
    {
        title.Text = titleText;
        placeholder.Text = titleText;
        subtitle.Text = subtitleText;
        subtitle.Visibility = string.IsNullOrWhiteSpace(subtitleText) ? ViewStates.Gone : ViewStates.Visible;
        UpdateDescription();
    }

    public void SetBadge(StatusTag? tag) => artwork.SetBadge(tag);

    public void SetScore(string? value)
    {
        score.Text = string.IsNullOrEmpty(value) ? null : $"★ {value}";
        score.Visibility = string.IsNullOrEmpty(value) ? ViewStates.Gone : ViewStates.Visible;
    }

    public void SetOffline(bool value)
    {
        offline = value;
        artwork.SetOffline(value);
        score.Alpha = value ? 0.5f : 1;
        placeholder.Alpha = value ? 0.5f : 1;
        UpdateDescription();
    }

    private void UpdateDescription() => ContentDescription = $"{title.Text}，{(offline ? "离线" : "在线")}";
}

public sealed class WideCard : LinearLayout
{
    private readonly CardArtwork artwork;
    private readonly TextView title;
    private readonly TextView caption;
    private readonly CardProgress progress;

    public WideCard(Context context) : base(context)
    {
        Orientation = Orientation.Vertical;
        artwork = new CardArtwork(context, "影片截帧", Dimens.CardRadius);
        var width = Dimens.Dp(context, Dimens.ContinueCardWidth);
        AddView(artwork, new LayoutParams(LayoutParams.MatchParent, (int)MathF.Round(width / Dimens.WideCardRatio)));
        title = ControlHelpers.Text(context, string.Empty, TextRole.CardTitle);
        title.SetShadowLayer(Dimens.Dp(context, Dimens.Space4), 0, Dimens.Dp(context, Dimens.Hairline), Palette.Black);
        artwork.AddView(title, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent, GravityFlags.Bottom)
        {
            LeftMargin = Dimens.Dp(context, Dimens.Space12),
            RightMargin = Dimens.Dp(context, Dimens.Space12),
            BottomMargin = Dimens.Dp(context, Dimens.Space16)
        });
        progress = new CardProgress(context);
        artwork.AddProgress(progress, Dimens.Space10, Dimens.StatusDot);
        caption = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
        caption.SetSingleLine();
        caption.Ellipsize = TextUtils.TruncateAt.End;
        AddView(caption, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, Dimens.StatusDot)
        });
        Clickable = true;
        Focusable = true;
        ControlHelpers.AddPressFeedback(this);
    }

    public void SetImageWidth(int px) =>
        artwork.LayoutParameters = new LayoutParams(LayoutParams.MatchParent, (int)MathF.Round(px / Dimens.WideCardRatio));

    public void SetBadge(StatusTag? tag) => artwork.SetBadge(tag);
    public void SetOffline(bool offline) => artwork.SetOffline(offline);

    public void SetContent(Drawable? image, string titleText, string? captionText, float value)
    {
        artwork.SetImage(image);
        title.Text = titleText;
        caption.Text = captionText;
        caption.Visibility = string.IsNullOrEmpty(captionText) ? ViewStates.Gone : ViewStates.Visible;
        ContentDescription = string.IsNullOrEmpty(captionText) ? titleText : $"{titleText}，{captionText}";
        progress.SetProgress(value);
    }
}

internal sealed class EpisodeContent : LinearLayout
{
    private readonly TextView title;
    private readonly TextView meta;
    private readonly TextView overview;

    public EpisodeContent(Context context) : base(context)
    {
        Orientation = Orientation.Vertical;
        title = ControlHelpers.Text(context, string.Empty, TextRole.EpisodeTitle);
        meta = ControlHelpers.Text(context, string.Empty, TextRole.FaintCaption);
        overview = ControlHelpers.Text(context, string.Empty, TextRole.CardSubtitle);
        overview.SetMaxLines(2);
        overview.Ellipsize = TextUtils.TruncateAt.End;
        AddView(title, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, Dimens.Space2),
            BottomMargin = Dimens.Dp(context, Dimens.Space2)
        });
        AddView(meta);
        AddView(overview, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, Dimens.Space4)
        });
    }

    public void SetMetaSuffix(string suffix)
    {
        var label = $"{meta.Text} · {suffix}";
        using var text = new SpannableString(label);
        using var warning = new global::Android.Text.Style.ForegroundColorSpan(Palette.Warning);
        text.SetSpan(warning, label.Length - suffix.Length, label.Length, SpanTypes.ExclusiveExclusive);
        meta.SetText(text, TextView.BufferType.Spannable);
    }

    public void SetText(string titleText, string? metaText, string? overviewText)
    {
        title.Text = titleText;
        meta.Text = metaText;
        meta.Visibility = string.IsNullOrEmpty(metaText) ? ViewStates.Gone : ViewStates.Visible;
        overview.Text = overviewText;
        overview.Visibility = string.IsNullOrEmpty(overviewText) ? ViewStates.Gone : ViewStates.Visible;
    }
}

public sealed class EpisodeRow : LinearLayout
{
    private readonly CardArtwork artwork;
    private readonly CardProgress progress;
    private readonly EpisodeContent copy;

    public EpisodeRow(Context context, float thumbnailWidthDp = Dimens.EpisodeThumbnailWidth, bool recent = false, bool tablet = false) : base(context)
    {
        Orientation = Orientation.Horizontal;
        SetGravity(recent ? GravityFlags.CenterVertical : GravityFlags.Top);
        var padding = Dimens.Dp(context, recent && tablet ? Dimens.Space10 : Dimens.Space8);
        SetPadding(0, padding, 0, padding);
        artwork = new CardArtwork(context, "剧集截帧", Dimens.Space10);
        progress = new CardProgress(context);
        artwork.AddProgress(progress, Dimens.Space8, Dimens.Space6);
        var width = Dimens.Dp(context, thumbnailWidthDp);
        AddView(artwork, new LayoutParams(width, (int)MathF.Round(width / Dimens.WideCardRatio))
        {
            RightMargin = Dimens.Dp(context, recent && tablet ? Dimens.Space18 : Dimens.Space12)
        });
        copy = new EpisodeContent(context);
        AddView(copy, new LayoutParams(0, LayoutParams.WrapContent, 1f));
        Clickable = true;
        Focusable = true;
        ControlHelpers.AddPressFeedback(this);
    }

    public void SetContent(Drawable? image, string title, string? meta, string? overview, float value = 0)
    {
        artwork.SetImage(image);
        copy.SetText(title, meta, overview);
        progress.SetProgress(value);
        ContentDescription = string.Join("，", new[] { title, meta, overview }.Where(text => !string.IsNullOrEmpty(text)));
    }

    public void SetText(string title, string? meta, string? overview)
    {
        copy.SetText(title, meta, overview);
        ContentDescription = string.Join("，", new[] { title, meta, overview }.Where(text => !string.IsNullOrEmpty(text)));
    }

    public void SetBadge(StatusTag? tag) => artwork.SetBadge(tag);
    public void SetOffline(bool value) => artwork.SetOffline(value);

    /// <summary>Adds the trailing delete button; tapping it does not click the row.</summary>
    public IconButton AddDeleteButton()
    {
        var button = new IconButton(Context!);
        button.SetIcon(Resource.Drawable.ic_x, "删除这条记录");
        button.SetIconSize(Dimens.Space20);
        AddView(button);
        return button;
    }

    public void SetMetaSuffix(string suffix)
    {
        copy.SetMetaSuffix(suffix);
        ContentDescription += $"，{suffix}";
    }
}

public sealed class EpisodeCard : LinearLayout
{
    private readonly CardArtwork artwork;
    private readonly CardProgress progress;
    private readonly EpisodeContent copy;

    public EpisodeCard(Context context) : base(context)
    {
        Orientation = Orientation.Vertical;
        artwork = new CardArtwork(context, "剧集截帧", Dimens.Space10);
        progress = new CardProgress(context);
        artwork.AddProgress(progress, Dimens.Space8, Dimens.Space6);
        AddView(artwork);
        Resize(Dimens.Dp(context, Dimens.EpisodeCardWidth));
        copy = new EpisodeContent(context);
        AddView(copy, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, Dimens.Space10)
        });
        Clickable = true;
        Focusable = true;
        ControlHelpers.AddPressFeedback(this);
    }

    public void SetContent(Drawable? image, string title, string? meta, string? overview = null, float value = 0)
    {
        artwork.SetImage(image);
        copy.SetText(title, meta, overview);
        progress.SetProgress(value);
        ContentDescription = string.Join("，", new[] { title, meta, overview }.Where(text => !string.IsNullOrEmpty(text)));
    }

    public void Resize(int width) =>
        artwork.LayoutParameters = new LayoutParams(LayoutParams.MatchParent, (int)MathF.Round(width / Dimens.WideCardRatio));

    public void SetText(string title, string? meta, string? overview)
    {
        copy.SetText(title, meta, overview);
        ContentDescription = string.Join("，", new[] { title, meta, overview }.Where(text => !string.IsNullOrEmpty(text)));
    }

    public void SetBadge(StatusTag? tag) => artwork.SetBadge(tag);
    public void SetOffline(bool value) => artwork.SetOffline(value);
}

public sealed class DetailBackdrop : FrameLayout
{
    private readonly Artwork artwork;

    public DetailBackdrop(Context context) : base(context)
    {
        artwork = new Artwork(context, "影片剧照", 0, Palette.OfflineImage);
        AddView(artwork, new LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        var fade = new GradientDrawable();
        fade.SetOrientation(GradientDrawable.Orientation.TopBottom);
        fade.SetColors([Palette.BackdropTopShade.ToArgb(), Color.Transparent.ToArgb(), Color.Transparent.ToArgb(),
            Palette.Background.ToArgb(), Palette.Background.ToArgb()], [0, 0.30f, 0.45f, 0.98f, 1]);
        AddView(new View(context) { Background = fade }, new LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
    }

    public void SetImage(Drawable? drawable) => artwork.SetImage(drawable);
    public void SetOffline(bool offline) => artwork.SetOffline(offline);
}

public sealed class HeroBanner : FrameLayout
{
    private readonly Artwork backdrop;
    private readonly LinearLayout copy;
    private readonly TextView eyebrow;
    private readonly TextView title;
    private readonly TextView meta;
    private string? metadata;
    private bool offline;

    public HeroBanner(Context context) : base(context)
    {
        SetBackgroundColor(Palette.Background);
        backdrop = new Artwork(context, "影片剧照", 0, Palette.OfflineHeroImage);
        AddView(backdrop, new LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        var fade = new GradientDrawable();
        fade.SetOrientation(GradientDrawable.Orientation.TopBottom);
        fade.SetColors([Color.Transparent.ToArgb(), Color.Transparent.ToArgb(), Palette.Background.ToArgb(),
            Palette.Background.ToArgb()], [0, 0.25f, 0.97f, 1]);
        AddView(new View(context) { Background = fade }, new LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        copy = new LinearLayout(context) { Orientation = Orientation.Vertical };
        eyebrow = ControlHelpers.Text(context, string.Empty, TextRole.Overline);
        copy.AddView(eyebrow);
        title = ControlHelpers.Text(context, string.Empty, TextRole.HeroTitle);
        title.SetMaxLines(2);
        title.Ellipsize = TextUtils.TruncateAt.End;
        copy.AddView(title, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, Dimens.Space4),
            BottomMargin = Dimens.Dp(context, Dimens.Space6)
        });
        meta = ControlHelpers.Text(context, string.Empty, TextRole.HeroMeta);
        copy.AddView(meta, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            BottomMargin = Dimens.Dp(context, Dimens.Space14)
        });
        var actions = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        PrimaryAction = new PillButton(context);
        SecondaryAction = new PillButton(context) { Tone = ButtonTone.Secondary };
        actions.AddView(PrimaryAction, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent));
        actions.AddView(SecondaryAction, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
        {
            LeftMargin = Dimens.Dp(context, Dimens.Space10)
        });
        copy.AddView(actions);
        AddView(copy, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent, GravityFlags.Bottom));
        SetTablet(false);
    }

    public PillButton PrimaryAction { get; }
    public PillButton SecondaryAction { get; }
    public void SetBackdrop(Drawable? drawable) => backdrop.SetImage(drawable);

    public void SetMetaText(string? metaText)
    {
        metadata = metaText;
        UpdateMeta();
    }

    public void SetTablet(bool tablet)
    {
        var margin = Dimens.Dp(Context!, tablet ? Dimens.TabletPageMargin : Dimens.PhonePageMargin);
        copy.SetPadding(margin, 0, margin, Dimens.Dp(Context!, tablet ? Dimens.Space40 : Dimens.Space18));
        TextStyles.Apply(title, TextRole.HeroTitle, tablet);
    }

    public void SetOffline(bool value)
    {
        offline = value;
        backdrop.SetOffline(value);
        UpdateMeta();
    }

    public void SetContent(Drawable? image, string titleText, string? subtitleText) =>
        SetContent(image, null, titleText, subtitleText, false);

    public void SetContent(Drawable? image, string? eyebrowText, string titleText, string? metaText, bool isOffline)
    {
        SetBackdrop(image);
        eyebrow.Text = eyebrowText;
        eyebrow.Visibility = string.IsNullOrEmpty(eyebrowText) ? ViewStates.Gone : ViewStates.Visible;
        title.Text = titleText;
        metadata = metaText;
        ContentDescription = $"{titleText}，首页影片大图";
        SetOffline(isOffline);
    }

    private void UpdateMeta()
    {
        const string offlineLabel = "服务器离线";
        var text = offline && !string.IsNullOrEmpty(metadata) ? $"{metadata} · {offlineLabel}" :
            offline ? offlineLabel : metadata ?? string.Empty;
        using var styled = new SpannableString(text);
        if (offline)
        {
            using var span = new global::Android.Text.Style.ForegroundColorSpan(Palette.Warning);
            styled.SetSpan(span, text.Length - offlineLabel.Length, text.Length, SpanTypes.ExclusiveExclusive);
        }
        meta.SetText(styled, TextView.BufferType.Spannable);
        meta.Visibility = text.Length == 0 ? ViewStates.Gone : ViewStates.Visible;
    }
}
