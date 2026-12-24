using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Core.Abstractions;
using CineGloss.Presentation.Player.Lookup;
using CineGloss.Presentation.Player.Subtitles;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player;

internal sealed class SubtitleOverlay : LinearLayout
{
    private readonly bool tablet;
    private readonly List<(SubtitleLine Line, WordTextView View)> wordEntries = [];
    private IReadOnlyList<SubtitleLine> lastLines = [];
    private bool lastLandscape;
    private bool lastShowPortrait;
    private SubtitleTextSize lastSize;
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

    protected override void OnSizeChanged(int width, int height, int oldWidth, int oldHeight)
    {
        base.OnSizeChanged(width, height, oldWidth, oldHeight);
        if (width <= 0 || width == oldWidth)
            return;
        // After a rotation Update runs before the new layout, so its lines still wrap at the old width.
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
                for (var j = 0; j < block.ChildCount; j++)
                    (block.GetChildAt(j) as TextView)?.SetMaxWidth(maxWidth);
            }
        });
    }

    public void Update(IReadOnlyList<SubtitleLine> lines, SubtitleSettings settings, bool landscape, bool opening, PlayerLookup? lookup)
    {
        if (opening || lines.Count == 0 || (!landscape && !settings.ShowOnPortraitVideo))
        {
            Visibility = ViewStates.Gone;
            lastLines = [];
            wordEntries.Clear();
            return;
        }

        Visibility = ViewStates.Visible;
        var parentWidth = (Parent as View)?.Width ?? Context!.Resources?.DisplayMetrics?.WidthPixels ?? 0;
        var maxWidth = parentWidth > 0 ? (int)MathF.Round(parentWidth * 0.82f) : lastMaxWidth;
        if (ReferenceEquals(lastLines, lines) &&
            lastLandscape == landscape &&
            lastShowPortrait == settings.ShowOnPortraitVideo &&
            lastSize == settings.OriginalSize &&
            lastMaxWidth == maxWidth)
        {
            RefreshDecorations(lookup);
            return;
        }

        lastLines = lines;
        lastLandscape = landscape;
        lastShowPortrait = settings.ShowOnPortraitVideo;
        lastSize = settings.OriginalSize;
        lastMaxWidth = maxWidth;

        RemoveAllViews();
        wordEntries.Clear();
        var (origSp, transSp) = landscape
            ? SubtitleSizes.Landscape(tablet, settings.OriginalSize)
            : (tablet ? 26f : 15f, tablet ? 21f : 13f);

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var block = new LinearLayout(Context!) { Orientation = Orientation.Vertical };
            block.SetGravity(GravityFlags.CenterHorizontal);
            block.SetClipChildren(false);
            block.SetClipToPadding(false);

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
                if (maxWidth > 0)
                    text.SetMaxWidth(maxWidth);
                text.SetLine(line);
                text.SetDecorations(lookup?.ForLine(line)?.Marks, lookup?.Card?.Span);
                wordEntries.Add((line, text));
                block.AddView(text, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent));
            }

            if (landscape || line.Words is not { Count: > 0 })
            {
                if (!string.IsNullOrEmpty(line.Translation))
                {
                    var tr = new WordTextView(Context!)
                    {
                        Outlined = true,
                        Text = line.Translation,
                        Gravity = GravityFlags.CenterHorizontal
                    };
                    tr.SetIncludeFontPadding(false);
                    TextStyles.ApplyFont(tr, line.TranslationUsesOriginalSize ? origSp : transSp, line.TranslationUsesOriginalSize ? 600 : 500);
                    tr.SetTextColor(Palette.Translation);
                    tr.SetLineSpacing(0, 1.25f);
                    if (maxWidth > 0)
                        tr.SetMaxWidth(maxWidth);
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
