using Android.Content;
using Android.Text;
using Android.Views;
using Android.Views.InputMethods;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Images;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Library;

namespace CineGloss.App.Android.Pages.Detail;

internal sealed class RematchPage : FrameLayout, IOverlayPage
{
    private readonly RematchViewModel model;
    private readonly RemoteThumbnails thumbnails;
    private readonly Action close;
    private readonly Action onMatched;
    private readonly Action openSettings;
    private readonly OverlayPanel panel;
    private readonly TextField queryField;
    private readonly LinearLayout statusArea;
    private readonly LinearLayout listArea;
    private readonly CancellationTokenSource lifetime = new();
    private CancellationTokenSource? searchCts;
    private CancellationTokenSource? thumbCts;
    private bool closed;
    private bool choosing;

    public RematchPage(
        Context context,
        RematchViewModel model,
        RemoteThumbnails thumbnails,
        Action close,
        Action onMatched,
        Action openSettings) : base(context)
    {
        this.model = model;
        this.thumbnails = thumbnails;
        this.close = close;
        this.onMatched = onMatched;
        this.openSettings = openSettings;

        panel = new OverlayPanel(context, "重新匹配", Back);
        panel.SetFooterVisible(false);
        panel.BackButton.SetIcon(Resource.Drawable.ic_back, "返回");

        queryField = new TextField(context) { FieldName = "搜索 TMDB" };
        queryField.Input.Hint = "输入片名搜索 TMDB";
        queryField.Input.InputType = InputTypes.ClassText;
        queryField.Input.ImeOptions = ImeAction.Search;
        queryField.Input.Text = model.Query;
        if (queryField.Input.Text is { Length: > 0 } existing)
            queryField.Input.SetSelection(existing.Length);
        queryField.Input.EditorAction += (_, args) =>
        {
            if (args.ActionId == ImeAction.Search || args.ActionId == ImeAction.Done)
            {
                HideKeyboard();
                _ = SearchAsync();
                args.Handled = true;
            }
        };
        panel.Content.AddView(queryField, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            BottomMargin = Dimens.Dp(context, Dimens.Space10)
        });

        statusArea = new LinearLayout(context) { Orientation = Orientation.Vertical };
        panel.Content.AddView(statusArea, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));

        listArea = new LinearLayout(context) { Orientation = Orientation.Vertical };
        panel.Content.AddView(listArea, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));

        AddView(panel, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        Render();

        if (model.IsConfigured && !string.IsNullOrWhiteSpace(model.Query))
            _ = SearchAsync();
    }

    public void LayoutFor(bool tablet, int availableHeight) =>
        panel.LayoutFor(tablet, availableHeight, showCloseOnTablet: true, tabletContentTop: Dimens.Space6);

    public void Back()
    {
        Close();
        close();
    }

    public void Close()
    {
        if (closed)
            return;
        closed = true;
        CancelPending(ref searchCts);
        CancelPending(ref thumbCts);
        lifetime.Cancel();
        lifetime.Dispose();
        HideKeyboard();
    }

    private async Task SearchAsync()
    {
        if (closed || choosing)
            return;

        CancelPending(ref searchCts);
        var cts = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        searchCts = cts;
        model.Query = queryField.Input.Text ?? string.Empty;

        try
        {
            var task = model.SearchAsync(cts.Token);
            Render();
            await task;
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            return;
        }

        if (!closed && ReferenceEquals(searchCts, cts))
            Render();
    }

    private async Task ChooseAsync(CandidateItem item)
    {
        if (closed || choosing)
            return;
        choosing = true;
        SetListEnabled(false);
        HideKeyboard();

        bool ok;
        try
        {
            // Keep an already-started rematch running even if the overlay closes.
            ok = await model.ChooseAsync(item, CancellationToken.None);
        }
        catch (Exception)
        {
            ok = false;
        }
        finally
        {
            choosing = false;
        }

        if (ok)
        {
            if (!closed)
            {
                Close();
                close();
            }
            onMatched();
            return;
        }

        if (!closed)
        {
            SetListEnabled(true);
            Render();
        }
    }

    private void Render()
    {
        CancelPending(ref thumbCts);
        var currentThumbCts = new CancellationTokenSource();
        thumbCts = currentThumbCts;

        statusArea.RemoveAllViews();
        listArea.RemoveAllViews();
        var context = Context!;

        var hasStatus = !string.IsNullOrWhiteSpace(model.StatusText);
        if (hasStatus)
        {
            var status = ControlHelpers.Text(context, model.StatusText, TextRole.Body);
            status.SetTextColor(Palette.SecondaryText);
            status.Gravity = GravityFlags.CenterHorizontal;
            var emptyPadV = Dimens.Dp(context, model.Results.Count == 0 ? 48 : Dimens.Space12);
            var emptyPadH = Dimens.Dp(context, Dimens.Space20);
            status.SetPadding(emptyPadH, emptyPadV, emptyPadH, model.Results.Count == 0 && model.IsConfigured ? emptyPadV : Dimens.Dp(context, Dimens.Space12));
            statusArea.AddView(status, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));

            if (!model.IsConfigured)
            {
                var goSettings = new PillButton(context) { Label = "去设置", Tone = ButtonTone.Primary };
                goSettings.Click += (_, _) =>
                {
                    Close();
                    close();
                    openSettings();
                };
                var lp = new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
                {
                    Gravity = GravityFlags.CenterHorizontal,
                    TopMargin = Dimens.Dp(context, Dimens.Space18),
                    BottomMargin = Dimens.Dp(context, 48)
                };
                statusArea.AddView(goSettings, lp);
            }
        }

        foreach (var item in model.Results)
        {
            var row = BuildResultRow(context, item, currentThumbCts.Token);
            listArea.AddView(row, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
            {
                BottomMargin = Dimens.Dp(context, Dimens.Space8)
            });
        }
        SetListEnabled(!choosing);
    }

    private View BuildResultRow(Context context, CandidateItem item, CancellationToken token)
    {
        var row = new LinearLayout(context)
        {
            Orientation = Orientation.Horizontal,
            Clickable = true,
            Focusable = true,
            Background = ControlHelpers.Shape(context, Palette.Fill, Dimens.ListRadius)
        };
        row.SetGravity(GravityFlags.CenterVertical);
        var padH = Dimens.Dp(context, Dimens.Space12);
        var padV = Dimens.Dp(context, Dimens.Space10);
        row.SetPadding(padH, padV, padH, padV);

        var thumb = new ImageView(context)
        {
            Background = ControlHelpers.Shape(context, Palette.FillSecondary, 8),
            ClipToOutline = true
        };
        thumb.SetScaleType(ImageView.ScaleType.CenterCrop);
        var thumbW = Dimens.Dp(context, 46);
        var thumbH = Dimens.Dp(context, 69);
        row.AddView(thumb, new LinearLayout.LayoutParams(thumbW, thumbH)
        {
            RightMargin = Dimens.Dp(context, Dimens.Space12)
        });

        var copy = new LinearLayout(context) { Orientation = Orientation.Vertical };
        var name = ControlHelpers.Text(context, item.Title, TextRole.BodyStrong);
        name.SetTextColor(Palette.Text);
        name.SetMaxLines(2);
        name.Ellipsize = TextUtils.TruncateAt.End;
        copy.AddView(name);

        var detail = ControlHelpers.Text(context, item.Detail, TextRole.FaintCaption);
        detail.SetTextColor(Palette.SecondaryText);
        copy.AddView(detail, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, 2)
        });

        row.AddView(copy, new LinearLayout.LayoutParams(0, LayoutParams.WrapContent, 1f));
        ControlHelpers.AddPressFeedback(row);
        row.Click += (_, _) => _ = ChooseAsync(item);

        if (!string.IsNullOrWhiteSpace(item.ThumbnailUrl))
        {
            _ = thumbnails.BindAsync(item.ThumbnailUrl, drawable =>
            {
                thumb.Post(() =>
                {
                    if (!closed && !token.IsCancellationRequested)
                        thumb.SetImageDrawable(drawable);
                });
            }, token);
        }

        return row;
    }

    private void SetListEnabled(bool enabled)
    {
        queryField.Input.Enabled = enabled;
        for (var i = 0; i < listArea.ChildCount; i++)
        {
            if (listArea.GetChildAt(i) is { } child)
            {
                child.Enabled = enabled;
                child.Clickable = enabled;
                child.Alpha = enabled ? 1f : 0.55f;
            }
        }
    }

    private void HideKeyboard()
    {
        if (WindowToken is { } token && Context?.GetSystemService(Context.InputMethodService) is InputMethodManager imm)
            imm.HideSoftInputFromWindow(token, HideSoftInputFlags.None);
    }

    private static void CancelPending(ref CancellationTokenSource? cts)
    {
        if (cts is null)
            return;
        var current = cts;
        cts = null;
        current.Cancel();
        current.Dispose();
    }
}
