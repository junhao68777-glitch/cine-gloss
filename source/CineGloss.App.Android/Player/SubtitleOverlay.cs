using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Player.Lookup;
using CineGloss.Presentation.Player.Subtitles;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player;

internal sealed class SubtitleOverlay : LinearLayout
{
    private readonly bool tablet;
    private readonly List<(SubtitleLine Line, WordTextView View)> wordEntries = [];
    private readonly List<(int CueIndex, View View)> translationTargets = [];
    private IReadOnlyList<SubtitleLine> lastLines = [];
    private bool lastLandscape;
    private bool lastShowPortrait;
    private bool lastUsesOnDemand;
    private SubtitleTextSize lastOriginalSize;
    private SubtitleTextSize lastTranslationSize;
    private int lastMaxWidth;

    public SubtitleOverlay(Context context, bool tablet) : base(context)
    {
        this.tablet = tablet;
        Orientation = Orientation.Vertical;
        SetGravity(GravityFlags.CenterHorizontal | GravityFlags.Bottom);
        SetClipChildren(false);
        SetClipToPadding(false);
        Clickable = false;
        Focusable = false;
        ImportantForAccessibility = ImportantForAccessibility.NoHideDescendants;
        Visibility = ViewStates.Gone;
    }

    public IEnumerable<WordTextView> WordViews => wordEntries.Select(entry => entry.View);

    public int? TranslationCueAt(float windowX, float windowY)
    {
        if (Visibility != ViewStates.Visible)
            return null;
        var loc = new int[2];
        for (var i = translationTargets.Count - 1; i >= 0; i--)
        {
            var (cueIndex, view) = translationTargets[i];
            if (!view.IsShown || view.Width <= 0 || view.Height <= 0)
                continue;
            view.GetLocationInWindow(loc);
            if (windowX >= loc[0] && windowX <= loc[0] + view.Width &&
                windowY >= loc[1] && windowY <= loc[1] + view.Height)
            {
                return cueIndex;
            }
        }
        return null;
    }

    protected override void OnSizeChanged(int width, int height, int oldWidth, int oldHeight)
    {
        base.OnSizeChanged(width, height, oldWidth, oldHeight);
        if (width <= 0 || width == oldWidth)
            return;
        Post(() =>
        {
            var maxWidth = (int)MathF.Round(Width * 0.82f);
            if (maxWidth <= 0 || maxWidth == lastMaxWidth)
                return;
            lastMaxWidth = maxWidth;
            for (var i = 0; i < ChildCount; i++)
            {
                if (GetChildAt(i) is not ViewGroup block)
                    continue;
                UpdateMaxWidthRecursive(block, maxWidth);
            }
        });
    }

    private static void UpdateMaxWidthRecursive(ViewGroup group, int maxWidth)
    {
        for (var j = 0; j < group.ChildCount; j++)
        {
            var child = group.GetChildAt(j);
            if (child is TextView tv)
                tv.SetMaxWidth(maxWidth);
            else if (child is ViewGroup nested)
                UpdateMaxWidthRecursive(nested, maxWidth);
        }
    }

    public void Update(
        IReadOnlyList<SubtitleLine> lines,
        SubtitleSettings settings,
        bool landscape,
        bool opening,
        PlayerLookup? lookup,
        bool usesOnDemandButton = false)
    {
        if (opening || lines.Count == 0 || (!landscape && !settings.ShowOnPortraitVideo))
        {
            Visibility = ViewStates.Gone;
            lastLines = [];
            wordEntries.Clear();
            translationTargets.Clear();
            return;
        }

        Visibility = ViewStates.Visible;
        var parentWidth = (Parent as View)?.Width ?? Context!.Resources?.DisplayMetrics?.WidthPixels ?? 0;
        var maxWidth = parentWidth > 0 ? (int)MathF.Round(parentWidth * 0.82f) : lastMaxWidth;
        if (ReferenceEquals(lastLines, lines) &&
            lastLandscape == landscape &&
            lastShowPortrait == settings.ShowOnPortraitVideo &&
            lastUsesOnDemand == usesOnDemandButton &&
            lastOriginalSize == settings.OriginalSize &&
            lastTranslationSize == settings.TranslationSize &&
            lastMaxWidth == maxWidth)
        {
            RefreshDecorations(lookup);
            return;
        }

        lastLines = lines;
        lastLandscape = landscape;
        lastShowPortrait = settings.ShowOnPortraitVideo;
        lastUsesOnDemand = usesOnDemandButton;
        lastOriginalSize = settings.OriginalSize;
        lastTranslationSize = settings.TranslationSize;
        lastMaxWidth = maxWidth;

        RemoveAllViews();
        wordEntries.Clear();
        translationTargets.Clear();
        var (origSp, transSp) = landscape
            ? SubtitleSizes.Landscape(tablet, settings.OriginalSize, settings.TranslationSize)
            : (tablet ? 26f : 15f, tablet ? 21f : 13f);

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var block = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
            block.SetGravity(GravityFlags.CenterHorizontal);
            block.SetClipChildren(false);
            block.SetClipToPadding(false);

            var showButton = landscape && usesOnDemandButton && line.Words is { Count: > 0 } &&
                string.IsNullOrEmpty(line.Translation) && string.IsNullOrEmpty(line.StatusText);

            if (line.Words is { Count: > 0 })
            {
                var text = new WordTextView(Context!)
                {
                    Outlined = true,
                    Gravity = GravityFlags.CenterHorizontal
                };
                text.SetIncludeFontPadding(false);
                TextStyles.ApplyFont(text, origSp, 600);
                text.SetTextColor(Palette.White);
                text.SetLineSpacing(0, 1.25f);
                var wordMaxWidth = showButton && maxWidth > 0
                    ? Math.Max(Dimens.Dp(Context!, 80), maxWidth - Dimens.Dp(Context!, 96))
                    : maxWidth;
                if (wordMaxWidth > 0)
                    text.SetMaxWidth(wordMaxWidth);
                text.SetLine(line);
                text.SetDecorations(lookup?.ForLine(line)?.Marks, lookup?.Card?.Span);
                wordEntries.Add((line, text));

                if (showButton)
                {
                    var row = new LinearLayout(Context!) { Orientation = Orientation.Horizontal };
                    row.SetGravity(GravityFlags.Center);
                    row.SetClipChildren(false);
                    row.SetClipToPadding(false);
                    var spacerSize = Dimens.Dp(Context!, 48);
                    row.AddView(new View(Context!) { Visibility = ViewStates.Invisible },
                        new LayoutParams(spacerSize, 1));
                    row.AddView(text, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent));
                    var revealBtn = new RevealTranslationButton(Context!) { TranslationCueIndex = line.CueIndex };
                    translationTargets.Add((line.CueIndex, revealBtn));
                    row.AddView(revealBtn, new LayoutParams(spacerSize, spacerSize));
                    block.AddView(row, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent));
                }
                else
                {
                    block.AddView(text, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent));
                }
            }

            if (landscape || line.Words is not { Count: > 0 })
            {
                if (!string.IsNullOrEmpty(line.Translation))
                {
                    var tr = new TranslationLineView(Context!, blurRadiusDp: 7f, outlined: true)
                    {
                        Gravity = GravityFlags.CenterHorizontal,
                        TranslationCueIndex = line.CueIndex
                    };
                    TextStyles.ApplyFont(tr, line.TranslationUsesOriginalSize ? origSp : transSp, line.TranslationUsesOriginalSize ? 600 : 500);
                    tr.SetTextColor(Palette.Translation);
                    if (maxWidth > 0)
                        tr.SetMaxWidth(maxWidth);
                    var hPad = Dimens.Dp(Context!, 12);
                    var vPad = Dimens.Dp(Context!, 2);
                    tr.SetPadding(hPad, vPad, hPad, vPad);
                    tr.SetTranslation(line.Translation, line.TranslationBlurred, isCurrent: true);
                    if (line.TranslationBlurred || (settings.DisplayMode == SubtitleDisplayMode.Original))
                        translationTargets.Add((line.CueIndex, tr));
                    block.AddView(tr, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
                    {
                        TopMargin = line.Words is { Count: > 0 } ? Dimens.Dp(Context!, 2) : 0
                    });
                }
                else if (landscape && !string.IsNullOrEmpty(line.StatusText))
                {
                    var status = new WordTextView(Context!)
                    {
                        Outlined = true,
                        Text = line.StatusText,
                        Gravity = GravityFlags.CenterHorizontal
                    };
                    status.SetIncludeFontPadding(false);
                    TextStyles.ApplyFont(status, 12, 400);
                    status.SetTextColor(Palette.FaintText);
                    if (maxWidth > 0)
                        status.SetMaxWidth(maxWidth);
                    block.AddView(status, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
                    {
                        TopMargin = Dimens.Dp(Context!, 2)
                    });
                }
            }

            if (block.ChildCount > 0)
            {
                AddView(block, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
                {
                    TopMargin = i > 0 ? Dimens.Dp(Context!, 6) : 0
                });
            }
        }
    }

    public void RefreshDecorations(PlayerLookup? lookup)
    {
        var span = lookup?.Card?.Span;
        foreach (var (line, view) in wordEntries)
            view.SetDecorations(lookup?.ForLine(line)?.Marks, span);
    }

    public void MoveToBottomMargin(int bottomPx, bool animate)
    {
        Animate()?.Cancel();
        var target = -bottomPx;
        if (!animate)
        {
            TranslationY = target;
            return;
        }
        Animate()!.TranslationY(target).SetDuration(Motion.Standard).Start();
    }
}
