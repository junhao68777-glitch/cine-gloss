using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;

namespace CineGloss.App.Android.SelfTest;

internal sealed class StyleGalleryPage : ScrollView
{
    private readonly LinearLayout content;

    public StyleGalleryPage(Context context) : base(context)
    {
        FillViewport = true;
        SetBackgroundColor(Palette.Background);
        content = new LinearLayout(context) { Orientation = Orientation.Vertical };
        content.SetPadding(Dimens.Dp(context, Dimens.PhonePageMargin), Dimens.Dp(context, Dimens.Space20),
            Dimens.Dp(context, Dimens.PhonePageMargin), Dimens.Dp(context, Dimens.Space40));
        AddView(content, new ViewGroup.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));

        AddSection("按钮");
        AddButtons();
        AddSection("图标与分段");
        AddNavigationAndSegments();
        AddSection("卡片");
        AddCards();
        AddSection("列表与输入");
        AddRowsAndFields();
        AddSection("状态");
        AddStates();
        AddSection("面板与步骤");
        AddOverlays();
    }

    private void AddSection(string title)
    {
        var header = new SectionHeader(Context!);
        header.SetContent(title);
        header.SetPadding(0, Dimens.Dp(Context!, Dimens.Space16), 0, Dimens.Dp(Context!, Dimens.Space8));
        content.AddView(header, MatchWidthWrapHeight());
    }

    private void AddButtons()
    {
        var row = NewRow();
        foreach (var (label, tone) in new[]
        {
            ("主按钮", ButtonTone.Primary), ("次要按钮", ButtonTone.Secondary), ("强调", ButtonTone.Accent), ("危险", ButtonTone.Danger)
        })
        {
            var button = NewButton(label, tone);
            row.AddView(button);
        }
        content.AddView(row, MatchWidthWrapHeight());

        var states = NewRow();
        var disabled = NewButton("禁用", ButtonTone.Secondary);
        disabled.SetButtonEnabled(false);
        var loading = NewButton("加载中", ButtonTone.Primary);
        loading.SetLoading(true);
        states.AddView(disabled);
        states.AddView(loading);
        content.AddView(states, MatchWidthWrapHeight());

        var icon = new IconButton(Context!);
        icon.SetIcon(Resource.Drawable.ic_search, "搜索");
        var iconSelected = new IconButton(Context!);
        iconSelected.SetIcon(Resource.Drawable.ic_gear, "设置");
        iconSelected.SetSelected(true);
        var iconRow = NewRow();
        iconRow.AddView(icon);
        iconRow.AddView(iconSelected);
        content.AddView(iconRow, MatchWidthWrapHeight());
    }

    private void AddNavigationAndSegments()
    {
        var segments = new SegmentedControl(Context!);
        segments.SetOptions(["电影", "电视剧", "最近观看"], 1);
        content.AddView(segments, MatchWidthWrapHeight());

        var navigation = new NavBar(Context!);
        navigation.SetItems(
        [
            (Resource.Drawable.ic_home, "首页"),
            (Resource.Drawable.ic_film, "媒体库"),
            (Resource.Drawable.ic_clock, "最近观看"),
            (Resource.Drawable.ic_gear, "设置")
        ], 0);
        content.AddView(navigation, MatchWidthWrapHeight());

        var topNavigation = new TopNav(Context!);
        topNavigation.SetItems(["首页", "电影", "电视剧", "最近观看"], 2);
        content.AddView(topNavigation, MatchWidthWrapHeight());
    }

    private void AddCards()
    {
        var posters = NewRow();
        var translated = new PosterCard(Context!);
        translated.SetTitle("已翻译状态");
        translated.SetTranslationStatus("已翻译", Palette.Success);
        translated.SetScore("8.1");
        var offline = new PosterCard(Context!);
        offline.SetTitle("离线状态");
        offline.SetOffline(true);
        offline.SetTranslationStatus("离线", Palette.Warning);
        posters.AddView(translated);
        posters.AddView(offline);
        content.AddView(posters, MatchWidthWrapHeight());

        var wide = new WideCard(Context!);
        wide.SetContent(null, "继续观看", "第 1 季 第 3 集 · 看到 38:20", 0.6f);
        content.AddView(wide, new LinearLayout.LayoutParams(Dimens.Dp(Context!, Dimens.ContinueCardWidth),
            (int)MathF.Round(Dimens.Dp(Context!, Dimens.ContinueCardWidth) / Dimens.WideCardRatio))
        {
            TopMargin = Dimens.Dp(Context!, Dimens.Space8),
            BottomMargin = Dimens.Dp(Context!, Dimens.Space8)
        });

        var hero = new HeroBanner(Context!);
        hero.SetContent(null, "首页大图", "剧照、渐变、主次按钮");
        hero.PrimaryAction.Label = "继续播放";
        hero.SecondaryAction.Label = "详情";
        content.AddView(hero, new LinearLayout.LayoutParams(LayoutParams.MatchParent, Dimens.Dp(Context!, Dimens.Space64 * 3))
        {
            TopMargin = Dimens.Dp(Context!, Dimens.Space8),
            BottomMargin = Dimens.Dp(Context!, Dimens.Space8)
        });

        var episode = new EpisodeRow(Context!);
        episode.SetContent(null, "第 3 集 · 夜色", "45 分钟 · 看到 12:30", "一行剧情简介，用于展示两行以内的辅助信息。");
        content.AddView(episode, MatchWidthWrapHeight());

        var episodeCard = new EpisodeCard(Context!);
        episodeCard.SetContent(null, "第 3 集 · 夜色", "这一集的简介，支持最多两行文字。");
        content.AddView(episodeCard, new LinearLayout.LayoutParams(Dimens.Dp(Context!, Dimens.EpisodeCardWidth),
            (int)MathF.Round(Dimens.Dp(Context!, Dimens.EpisodeCardWidth) / Dimens.WideCardRatio) + Dimens.Dp(Context!, Dimens.Space64))
        {
            TopMargin = Dimens.Dp(Context!, Dimens.Space8),
            BottomMargin = Dimens.Dp(Context!, Dimens.Space8)
        });

        var chipRow = NewRow();
        chipRow.AddView(new Chip(Context!) { Text = "电影" });
        chipRow.AddView(new CountPill(Context!) { Text = "128" });
        content.AddView(chipRow, MatchWidthWrapHeight());
    }

    private void AddRowsAndFields()
    {
        var row = new ListRow(Context!);
        row.SetContent("媒体服务器", "管理 Jellyfin 和 Emby 连接");
        row.SetLeadingIcon(Resource.Drawable.ic_server, "媒体服务器");
        row.SetTrailing(new Toggle(Context!));
        content.AddView(row, MatchWidthWrapHeight());

        var field = new TextField(Context!);
        field.Input.Hint = "服务器地址";
        field.Input.SetText("http://192.168.1.10:8096", TextView.BufferType.Normal);
        content.AddView(field, MatchWidthWrapHeight());

        var errorField = new TextField(Context!);
        errorField.Input.Hint = "密码";
        errorField.Input.InputType = global::Android.Text.InputTypes.ClassText | global::Android.Text.InputTypes.TextVariationPassword;
        errorField.SetError("用户名或密码错误。");
        content.AddView(errorField, MatchWidthWrapHeight());
    }

    private void AddStates()
    {
        var skeleton = new SkeletonBlock(Context!);
        skeleton.AddLine(0.82f);
        skeleton.AddLine(0.55f);
        content.AddView(skeleton, new LinearLayout.LayoutParams(LayoutParams.MatchParent, Dimens.Dp(Context!, Dimens.EpisodeRowHeight))
        {
            TopMargin = Dimens.Dp(Context!, Dimens.Space8),
            BottomMargin = Dimens.Dp(Context!, Dimens.Space8)
        });

        var spinner = new CineGloss.App.Android.Ui.Controls.Spinner(Context!);
        content.AddView(spinner, new LinearLayout.LayoutParams(Dimens.Dp(Context!, Dimens.SpinnerSize),
            Dimens.Dp(Context!, Dimens.SpinnerSize)));

        var banner = new Banner(Context!);
        banner.SetStatus("服务器离线，显示上次同步的资料", Palette.Warning, "重试");
        content.AddView(banner, MatchWidthWrapHeight());

        var empty = new EmptyState(Context!);
        empty.SetContent("媒体库还是空的", "连接媒体服务器或添加文件夹");
        empty.AddAction(NewButton("连接媒体服务器", ButtonTone.Primary));
        empty.AddAction(NewButton("添加文件夹", ButtonTone.Secondary));
        content.AddView(empty, MatchWidthWrapHeight());

        var toast = new CineGloss.App.Android.Ui.Controls.Toast(Context!);
        toast.Text = "已同步";
        toast.Alpha = 1;
        content.AddView(toast, MatchWidthWrapHeight());
    }

    private void AddOverlays()
    {
        var step = new StepIndicator(Context!);
        step.SetStep(2);
        content.AddView(step, MatchWidthWrapHeight());

        var menu = new CineGloss.App.Android.Ui.Controls.PopupMenu(Context!);
        menu.SetItems(["最近添加", "片名", "年份", "评分"], 0);
        content.AddView(menu, new LinearLayout.LayoutParams(Dimens.Dp(Context!, Dimens.PopupMinWidth), LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(Context!, Dimens.Space8)
        });

        var dialog = new CineGloss.App.Android.Ui.Controls.Dialog(Context!);
        dialog.SetContent("断开媒体服务器？", "这台服务器上的影片会从媒体库和最近观看里移除。");
        dialog.AddAction(NewButton("取消", ButtonTone.Secondary));
        dialog.AddAction(NewButton("断开", ButtonTone.Danger));
        content.AddView(dialog, new LinearLayout.LayoutParams(LayoutParams.MatchParent, Dimens.Dp(Context!, Dimens.GalleryOverlayHeight)));

        var sheet = new FullPageSheet(Context!);
        sheet.SetTitle("媒体库");
        sheet.SetContent(ControlHelpers.Text(Context!, "手机整页 · 平板对话框", TextRole.Body));
        content.AddView(sheet, new LinearLayout.LayoutParams(LayoutParams.MatchParent,
            Dimens.Dp(Context!, Dimens.Space64 * 3)));
    }

    private PillButton NewButton(string label, ButtonTone tone)
    {
        var button = new PillButton(Context!) { Label = label, Tone = tone };
        return button;
    }

    private LinearLayout NewRow()
    {
        var row = new LinearLayout(Context!) { Orientation = Orientation.Horizontal };
        row.SetGravity(GravityFlags.CenterVertical);
        row.SetPadding(0, Dimens.Dp(Context!, Dimens.Space4), 0, Dimens.Dp(Context!, Dimens.Space4));
        return row;
    }

    private LinearLayout.LayoutParams MatchWidthWrapHeight() =>
        new(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(Context!, Dimens.Space4),
            BottomMargin = Dimens.Dp(Context!, Dimens.Space4)
        };
}
