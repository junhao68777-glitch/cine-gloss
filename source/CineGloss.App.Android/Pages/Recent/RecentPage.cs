using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Shell;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Images;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Navigation;
using CineGloss.Presentation.Recent;

namespace CineGloss.App.Android.Pages.Recent;

internal sealed class RecentPage : ScrollView, IBrowserPage
{
    private readonly RecentViewModel model;
    private readonly BitmapLoader images;
    private readonly Action<string, bool> play;
    private readonly Action<string, string, string, Action> confirm;
    private readonly Action<string> toast;
    private readonly LinearLayout content;
    private readonly List<(string MediaId, EpisodeRow Row)> rowBindings = [];
    private readonly ScrollTracker tracker = new();
    private CancellationTokenSource? imageRequests;
    private CountPill? count;
    private bool tablet;
    private int topInset;

    public RecentPage(Context context, RecentViewModel model, BitmapLoader images, Action<string, bool> play,
        Action<string, string, string, Action> confirm, Action<string> toast) : base(context)
    {
        this.model = model;
        this.images = images;
        this.play = play;
        this.confirm = confirm;
        this.toast = toast;
        FillViewport = true;
        VerticalScrollBarEnabled = false;
        content = new LinearLayout(context) { Orientation = Orientation.Vertical };
        AddView(content);
        tracker.Attach(this);
        ScrollChange += (_, _) => Scrolled?.Invoke(this, EventArgs.Empty);
    }

    public int ScrollOffset => ScrollY;
    public event EventHandler? Scrolled;

    public PageState Capture() => new() { Position = tracker.Position };

    public void Restore(PageState state) => tracker.Position = state.Position;

    public void SetViewport(int width, bool tablet, int topInset)
    {
        if (this.tablet == tablet && this.topInset == topInset)
            return;
        this.tablet = tablet;
        this.topInset = topInset;
        if (IsAttachedToWindow)
            Render();
    }

    public void Reload()
    {
        model.Reload();
        Render();
    }

    public void RefreshStatus()
    {
        var oldIds = model.Items.Select(i => i.MediaId).ToArray();
        model.Reload();
        if (!oldIds.SequenceEqual(model.Items.Select(i => i.MediaId)))
        {
            Render();
            return;
        }
        var map = model.Items.ToDictionary(i => i.MediaId, StringComparer.Ordinal);
        foreach (var (id, row) in rowBindings)
        {
            if (!map.TryGetValue(id, out var item))
                continue;
            ApplyBadge(row, item);
            row.SetText(item.Title, string.Join(" · ", new[] { item.ServerName, item.Detail }.OfType<string>()),
                item.IsSourceMissing ? "源文件已移动或删除" : null);
            if (item.IsOffline)
                row.SetMetaSuffix("服务器离线");
        }
    }

    private void Render()
    {
        Release();
        rowBindings.Clear();
        imageRequests = new CancellationTokenSource();
        var context = Context!;
        tracker.Clear();
        content.RemoveAllViews();
        var margin = Dimens.Dp(context, tablet ? Dimens.TabletPageMargin : Dimens.PhonePageMargin);
        content.SetPadding(0, topInset + Dimens.Dp(context,
            tablet ? Dimens.TabletHeadingOffset : Dimens.PhoneLibraryHeadingOffset), 0, margin);
        var header = new LinearLayout(context);
        header.SetPadding(margin, 0, margin, Dimens.Dp(context, Dimens.Space12));
        header.SetGravity(GravityFlags.CenterVertical);
        header.AddView(ControlHelpers.Text(context, "最近观看", TextRole.PageTitle, tablet));
        count = null;
        if (!model.IsEmpty)
        {
            count = new CountPill(context) { Text = model.Items.Count.ToString() };
            header.AddView(count, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
            {
                LeftMargin = Dimens.Dp(context, Dimens.Space8)
            });
            header.AddView(new View(context), new LinearLayout.LayoutParams(0, 0, 1f));
            var clear = new PillButton(context) { Label = "全部清空", Tone = ButtonTone.Quiet, Compact = true };
            clear.SetMinimumHeight(Dimens.Dp(context, Dimens.Space48));
            clear.Click += (_, _) => confirm("全部清空观看记录？", model.ClearText("这台设备"), "清空", () =>
            {
                model.ClearAll();
                Render();
                toast("已清空");
            });
            header.AddView(clear);
        }
        content.AddView(header);
        if (model.IsEmpty)
        {
            var state = new EmptyState(context);
            state.SetContent("还没有观看记录", "开始播放后，看过的影片会出现在这里。");
            content.AddView(state);
        }
        foreach (var item in model.Items)
            AddRow(item, margin);
        tracker.Restore();
    }

    private void AddRow(RecentItem item, int left)
    {
        var context = Context!;
        var thumbnail = tablet ? Dimens.TabletRecentWidth : Dimens.PhoneRecentWidth;
        var row = new EpisodeRow(context, thumbnail, recent: true, tablet) { Alpha = item.IsOffline ? 0.58f : 1f };
        row.SetPadding(left, row.PaddingTop, Dimens.Dp(context, tablet ? Dimens.Space30 : Dimens.Space4), row.PaddingBottom);
        ApplyBadge(row, item);
        void Bind(global::Android.Graphics.Drawables.Drawable? image)
        {
            row.SetContent(image, item.Title, string.Join(" · ", new[] { item.ServerName, item.Detail }.OfType<string>()),
                item.IsSourceMissing ? "源文件已移动或删除" : null, (float)item.Progress);
            if (item.IsOffline)
                row.SetMetaSuffix("服务器离线");
        }
        Bind(null);
        row.Click += (_, _) => play(item.Path, false);
        row.AddDeleteButton().Click += (_, _) => Delete(item.MediaId, row);
        rowBindings.Add((item.MediaId, row));
        content.AddView(row, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
        tracker.Add(item.MediaId, row);
        var width = Dimens.Dp(context, thumbnail);
        _ = images.BindAsync(item.ImagePath, width, (int)MathF.Round(width / Dimens.WideCardRatio), Bind, imageRequests!.Token);
    }

    // Only the deleted row is taken out, so the list stays where the user scrolled it.
    private void Delete(string mediaId, EpisodeRow row)
    {
        model.Delete(mediaId);
        rowBindings.RemoveAll(binding => binding.MediaId == mediaId);
        content.RemoveView(row);
        if (model.IsEmpty)
            Render();
        else if (count is not null)
            count.Text = model.Items.Count.ToString();
        toast("已删除这条记录");
    }

    private static void ApplyBadge(EpisodeRow row, RecentItem item)
    {
        if (item.TranslationText == "已翻译")
            row.SetBadge(new StatusTag(item.TranslationText, StatusTone.Success));
        else if (item.TranslationText == "部分翻译")
            row.SetBadge(new StatusTag(item.TranslationText, StatusTone.Warning));
        else if (item.TranslationText.StartsWith("翻译中", StringComparison.Ordinal))
            row.SetBadge(new StatusTag(item.TranslationText, StatusTone.Accent));
        else
            row.SetBadge(null);
    }

    public void Release()
    {
        imageRequests?.Cancel();
        imageRequests?.Dispose();
        imageRequests = null;
    }
}
