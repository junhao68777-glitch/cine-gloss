using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Shell;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Images;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Recent;

namespace CineGloss.App.Android.Pages.Recent;

internal sealed class RecentPage : ScrollView, IBrowserPage
{
    private readonly RecentViewModel model;
    private readonly BitmapLoader images;
    private readonly Action<string, bool> play;
    private readonly Action<string> showMessage;
    private readonly LinearLayout content;
    private CancellationTokenSource? imageRequests;

    public RecentPage(Context context, RecentViewModel model, BitmapLoader images, Action<string, bool> play,
        Action<string> showMessage) : base(context)
    {
        this.model = model;
        this.images = images;
        this.play = play;
        this.showMessage = showMessage;
        FillViewport = true;
        content = new LinearLayout(context) { Orientation = Orientation.Vertical };
        AddView(content);
    }

    public void SetViewport(int width, bool tablet, int topInset)
    {
        var margin = Dimens.Dp(Context!, tablet ? Dimens.TabletPageMargin : Dimens.PhonePageMargin);
        content.SetPadding(margin, topInset + Dimens.Dp(Context!, Dimens.Space16), margin, margin);
    }

    public void Reload()
    {
        Release();
        imageRequests = new CancellationTokenSource();
        model.Reload();
        content.RemoveAllViews();
        content.AddView(ControlHelpers.Text(Context!, "最近观看", TextRole.PageTitle));
        if (model.IsEmpty)
        {
            var state = new EmptyState(Context!);
            state.SetContent("还没有观看记录", "开始播放后，看过的影片会出现在这里。");
            content.AddView(state);
        }
        foreach (var item in model.Items)
            AddRow(item);
    }

    private void AddRow(RecentItem item)
    {
        var context = Context!;
        var row = new EpisodeRow(context) { Alpha = item.IsOffline ? 0.58f : 1f };
        var state = item.IsOffline ? "服务器离线" : item.IsSourceMissing ? "无法访问文件" : item.TranslationText;
        row.SetContent(null, item.Title, item.Detail, state);
        row.Click += (_, _) =>
        {
            if (item.IsOffline)
                showMessage($"服务器“{item.ServerName}”现在连不上");
            else if (!item.IsSourceMissing)
                play(item.Path, false);
        };
        content.AddView(row, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, Dimens.Space8)
        });
        var width = Dimens.Dp(context, Dimens.EpisodeThumbnailWidth);
        _ = images.BindAsync(item.ImagePath, width, (int)(width / Dimens.WideCardRatio),
            image => row.SetContent(image, item.Title, item.Detail, state), imageRequests!.Token);
    }

    public void Release()
    {
        imageRequests?.Cancel();
        imageRequests?.Dispose();
        imageRequests = null;
    }
}
