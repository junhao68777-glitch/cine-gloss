using Android.Content;
using Android.Content.Res;
using Android.Graphics;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Player.Subtitles;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Player;

internal sealed class SubtitleStatusView : LinearLayout
{
    private static readonly Color PillBackground = Color.Argb(184, 20, 20, 25);
    private static readonly Color RetryTextColor = Color.ParseColor("#9FBCFF");

    private readonly bool pill;
    private readonly Action retry;
    private readonly Action? addSubtitle;
    private SubtitleLoadStatus? renderedStatus;
    private SubtitleFailureReason renderedReason;
    private bool renderedServer;
    private int renderedPercent = -1;
    private TextView? loadingLabel;

    public SubtitleStatusView(Context context, bool pill, Action retry, Action? addSubtitle = null) : base(context)
    {
        this.pill = pill;
        this.retry = retry;
        this.addSubtitle = addSubtitle;
        Orientation = pill ? Orientation.Horizontal : Orientation.Vertical;
        SetGravity(GravityFlags.Center);
        if (pill)
        {
            SetMinimumHeight(Dp(40));
            SetPadding(Dp(16), 0, Dp(16), 0);
            Background = ControlHelpers.Shape(context, PillBackground, Dimens.PillRadius);
        }
        else
        {
            SetPadding(Dp(30), Dp(64), Dp(30), Dp(24));
        }
        Visibility = ViewStates.Gone;
    }

    public void Update(PlayerSubtitles? subtitles, bool isServer, bool opening, bool controlsVisible)
    {
        if (opening || subtitles is null || subtitles.Status == SubtitleLoadStatus.Ready)
        {
            Visibility = ViewStates.Gone;
            return;
        }

        var status = subtitles.Status;
        var reason = subtitles.FailureReason;
        var percent = (int)Math.Clamp(Math.Round((subtitles.LoadProgress ?? 0) * 100), 0, 100);

        if (pill && status != SubtitleLoadStatus.Loading && !controlsVisible)
        {
            Visibility = ViewStates.Gone;
            return;
        }

        Visibility = ViewStates.Visible;
        if (status == SubtitleLoadStatus.Loading && renderedStatus == status && loadingLabel is not null)
        {
            if (renderedPercent != percent)
            {
                renderedPercent = percent;
                loadingLabel.Text = $"正在读取字幕 {percent}%";
            }
            return;
        }

        if (renderedStatus == status && renderedReason == reason && renderedServer == isServer && renderedPercent == percent)
            return;

        renderedStatus = status;
        renderedReason = reason;
        renderedServer = isServer;
        renderedPercent = percent;
        loadingLabel = null;
        RemoveAllViews();

        if (pill)
            BuildPill(status, percent);
        else
            BuildBlock(status, reason, isServer, percent);
    }

    private void BuildPill(SubtitleLoadStatus status, int percent)
    {
        var context = Context!;
        if (status == SubtitleLoadStatus.Loading)
        {
            var spinner = new ProgressBar(context) { Indeterminate = true };
            spinner.IndeterminateTintList = ColorStateList.ValueOf(Palette.SecondaryText);
            var size = Dp(16);
            AddView(spinner, new LayoutParams(size, size) { RightMargin = Dp(10) });

            var text = ControlHelpers.Text(context, $"正在读取字幕 {percent}%", TextRole.BodyStrong);
            text.SetTextColor(Palette.SecondaryText);
            AddView(text);
            loadingLabel = text;
        }
        else if (status == SubtitleLoadStatus.Failed)
        {
            var text = ControlHelpers.Text(context, "字幕读取失败", TextRole.BodyStrong);
            text.SetTextColor(Palette.SecondaryText);
            AddView(text);

            var button = ControlHelpers.Text(context, "重试", TextRole.BodyStrong);
            button.SetTextColor(RetryTextColor);
            TextStyles.ApplyFont(button, 14, 700);
            button.Gravity = GravityFlags.Center;
            button.SetMinimumHeight(Dp(40));
            button.SetPadding(Dp(10), 0, Dp(10), 0);
            button.Clickable = true;
            button.Focusable = true;
            button.Click += (_, _) => retry();
            ControlHelpers.AddPressFeedback(button);
            AddView(button, new LayoutParams(LayoutParams.WrapContent, Dp(40))
            {
                LeftMargin = Dp(2),
                RightMargin = -Dp(10)
            });
        }
        else
        {
            var text = ControlHelpers.Text(context, "没有可用的字幕", TextRole.BodyStrong);
            text.SetTextColor(Palette.SecondaryText);
            AddView(text);

            if (addSubtitle is not null)
            {
                var button = ControlHelpers.Text(context, "添加字幕文件", TextRole.BodyStrong);
                button.SetTextColor(RetryTextColor);
                TextStyles.ApplyFont(button, 14, 700);
                button.Gravity = GravityFlags.Center;
                button.SetMinimumHeight(Dp(40));
                button.SetPadding(Dp(10), 0, Dp(10), 0);
                button.Clickable = true;
                button.Focusable = true;
                button.Click += (_, _) => addSubtitle();
                ControlHelpers.AddPressFeedback(button);
                AddView(button, new LayoutParams(LayoutParams.WrapContent, Dp(40))
                {
                    LeftMargin = Dp(2),
                    RightMargin = -Dp(10)
                });
            }
        }
    }

    private void BuildBlock(SubtitleLoadStatus status, SubtitleFailureReason reason, bool isServer, int percent)
    {
        var context = Context!;
        var iconBox = new FrameLayout(context)
        {
            Background = ControlHelpers.Shape(context, Palette.Fill, Dimens.PillRadius)
        };
        if (status == SubtitleLoadStatus.Loading)
        {
            var spinner = new ProgressBar(context) { Indeterminate = true };
            spinner.IndeterminateTintList = ColorStateList.ValueOf(Palette.SecondaryText);
            iconBox.AddView(spinner, new FrameLayout.LayoutParams(Dp(26), Dp(26), GravityFlags.Center));
        }
        else
        {
            var glyph = new ImageView(context) { ImportantForAccessibility = ImportantForAccessibility.No };
            glyph.SetImageResource(status == SubtitleLoadStatus.Failed ? Resource.Drawable.ic_wifioff : Resource.Drawable.ic_cc);
            glyph.SetColorFilter(Palette.SecondaryText);
            iconBox.AddView(glyph, new FrameLayout.LayoutParams(Dp(26), Dp(26), GravityFlags.Center));
        }
        AddView(iconBox, new LayoutParams(Dp(56), Dp(56)));

        var titleText = status switch
        {
            SubtitleLoadStatus.Loading => $"正在读取字幕 {percent}%",
            SubtitleLoadStatus.Failed => "字幕读取失败",
            _ => "没有可用的字幕"
        };
        var title = ControlHelpers.Text(context, titleText, TextRole.BodyStrong);
        TextStyles.ApplyFont(title, 17, 700);
        title.SetTextColor(Palette.Text);
        title.Gravity = GravityFlags.Center;
        AddView(title, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
        {
            TopMargin = Dp(14),
            BottomMargin = Dp(4)
        });
        if (status == SubtitleLoadStatus.Loading)
            loadingLabel = title;

        var descText = status switch
        {
            SubtitleLoadStatus.Loading => "可以先看画面，读完后自动显示",
            SubtitleLoadStatus.Failed when isServer && reason == SubtitleFailureReason.Read
                => "和服务器的连接中断了。重新连上后会自动再读一次。",
            SubtitleLoadStatus.Failed => "这个文件的字幕读不出来。",
            _ => "视频里没有英文或中文的文字字幕。图形字幕不能显示，也不能查词。"
        };
        var desc = ControlHelpers.Text(context, descText, TextRole.Body);
        desc.SetTextColor(Palette.SecondaryText);
        desc.Gravity = GravityFlags.Center;
        AddView(desc, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));

        if (status == SubtitleLoadStatus.Failed)
        {
            var button = new PillButton(context) { Label = "重试", Tone = ButtonTone.Secondary };
            button.SetIcon(Resource.Drawable.ic_refresh);
            button.Click += (_, _) => retry();
            AddView(button, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
            {
                TopMargin = Dp(18)
            });
        }
        else if (status == SubtitleLoadStatus.NoCandidates && addSubtitle is not null)
        {
            var button = new PillButton(context) { Label = "添加字幕文件", Tone = ButtonTone.Secondary };
            button.SetIcon(Resource.Drawable.ic_file);
            button.Click += (_, _) => addSubtitle();
            AddView(button, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
            {
                TopMargin = Dp(18)
            });
        }
    }

    private int Dp(float value) => Dimens.Dp(Context!, value);
}
