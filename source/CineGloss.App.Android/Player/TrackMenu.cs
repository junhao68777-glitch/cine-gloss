using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Text;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Player.Subtitles;
using Orientation = Android.Widget.Orientation;
using LayoutParams = Android.Views.ViewGroup.LayoutParams;

namespace CineGloss.App.Android.Player;

internal sealed class TrackMenu
{
    private static readonly Color BorderColor = Color.Argb(26, 255, 255, 255);

    private readonly Context context;
    private readonly PlayerViewModel model;
    private readonly bool opening;
    private readonly bool landscape;
    private readonly bool tablet;
    private readonly Action onDismiss;
    private readonly Action? addSubtitle;
    private PopupWindow? popup;

    public TrackMenu(Context context, PlayerViewModel model, bool opening, bool landscape, bool tablet, Action onDismiss,
        Action? addSubtitle = null)
    {
        this.context = context;
        this.model = model;
        this.opening = opening;
        this.landscape = landscape;
        this.tablet = tablet;
        this.onDismiss = onDismiss;
        this.addSubtitle = addSubtitle;
    }

    public PopupWindow Show(View root, View anchor, bool above)
    {
        var isSheet = !landscape && !tablet;
        View selectedSubtitleRow = null!;
        ScrollView rightScroll;
        View content;

        if (isSheet)
        {
            var panel = new LinearLayout(context) { Orientation = Orientation.Vertical };
            var bg = new GradientDrawable();
            bg.SetColor(Palette.MenuBackground);
            bg.SetCornerRadii([Dp(22), Dp(22), Dp(22), Dp(22), 0, 0, 0, 0]);
            bg.SetStroke(Dp(1), BorderColor);
            panel.Background = bg;
            panel.SetPadding(Dp(14), Dp(8), Dp(14), Dp(22));

            var grab = new View(context) { Background = ControlHelpers.Shape(context, Palette.FillSelected, 4) };
            panel.AddView(grab, new LinearLayout.LayoutParams(Dp(36), Dp(4))
            {
                Gravity = GravityFlags.CenterHorizontal,
                TopMargin = Dp(2),
                BottomMargin = Dp(10)
            });

            var scroll = new ScrollView(context) { VerticalScrollBarEnabled = false };
            var column = new LinearLayout(context) { Orientation = Orientation.Vertical };
            AddAudioSection(column);
            AddSubtitleSection(column, ref selectedSubtitleRow!);
            scroll.AddView(column);
            panel.AddView(scroll, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
            rightScroll = scroll;
            content = panel;
        }
        else
        {
            var panel = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            var bg = ControlHelpers.Shape(context, Palette.MenuBackground, 18);
            bg.SetStroke(Dp(1), BorderColor);
            panel.Background = bg;
            panel.SetPadding(Dp(8), Dp(8), Dp(8), Dp(8));

            var leftScroll = new ScrollView(context) { VerticalScrollBarEnabled = false };
            var leftCol = new LinearLayout(context) { Orientation = Orientation.Vertical };
            leftCol.SetPadding(Dp(6), 0, Dp(6), 0);
            AddAudioSection(leftCol);
            leftScroll.AddView(leftCol);
            panel.AddView(leftScroll, new LinearLayout.LayoutParams(Dp(230), LayoutParams.WrapContent));

            var divider = new View(context);
            divider.SetBackgroundColor(Palette.Divider);
            panel.AddView(divider, new LinearLayout.LayoutParams(Dp(1), LayoutParams.MatchParent));

            rightScroll = new ScrollView(context) { VerticalScrollBarEnabled = false };
            var rightCol = new LinearLayout(context) { Orientation = Orientation.Vertical };
            rightCol.SetPadding(Dp(6), 0, Dp(6), 0);
            AddSubtitleSection(rightCol, ref selectedSubtitleRow!);
            rightScroll.AddView(rightCol);
            panel.AddView(rightScroll, new LinearLayout.LayoutParams(0, LayoutParams.WrapContent, 1f));
            content = panel;
        }

        var maxWidth = root.Width > 0 ? root.Width : (context.Resources?.DisplayMetrics?.WidthPixels ?? Dp(600));
        var maxHeight = root.Height > 0 ? root.Height : (context.Resources?.DisplayMetrics?.HeightPixels ?? Dp(800));
        var width = isSheet ? maxWidth : Math.Min(Dp(600), Math.Max(Dp(320), maxWidth - Dp(24)));
        var heightCap = isSheet ? (int)(maxHeight * 0.7f) : Dp(tablet ? 420 : 304);

        content.Measure(
            View.MeasureSpec.MakeMeasureSpec(width, MeasureSpecMode.Exactly),
            View.MeasureSpec.MakeMeasureSpec(heightCap, MeasureSpecMode.AtMost));
        var height = Math.Min(heightCap, Math.Max(Dp(96), content.MeasuredHeight));

        var window = new PopupWindow(content, width, height, true)
        {
            OutsideTouchable = true,
            Elevation = Dp(18)
        };
        window.SetBackgroundDrawable(new ColorDrawable(Color.Transparent));
        window.DismissEvent += (_, _) => onDismiss();
        popup = window;

        if (isSheet)
        {
            window.ShowAtLocation(root, GravityFlags.Bottom | GravityFlags.CenterHorizontal, 0, 0);
        }
        else
        {
            var anchorPos = new int[2];
            anchor.GetLocationInWindow(anchorPos);
            var edge = Dp(12);
            var minX = Math.Max(root.PaddingLeft, edge);
            var maxX = Math.Max(minX, maxWidth - width - Math.Max(root.PaddingRight, edge));
            var x = Math.Clamp(anchorPos[0], minX, maxX);
            var y = above ? anchorPos[1] - height - Dp(6) : anchorPos[1] + anchor.Height + Dp(6);
            y = Math.Clamp(y, root.PaddingTop, Math.Max(root.PaddingTop, maxHeight - height - root.PaddingBottom));
            window.ShowAtLocation(root, GravityFlags.Top | GravityFlags.Left, x, y);
        }

        if (selectedSubtitleRow is { } target)
        {
            rightScroll.Post(() =>
            {
                var top = Math.Max(0, target.Top - Dp(48));
                rightScroll.ScrollTo(0, top);
            });
        }

        return window;
    }

    private void AddAudioSection(LinearLayout parent)
    {
        parent.AddView(MakeHeader("音轨", null));
        var tracks = model.AudioTracks;
        if (tracks.Count == 0)
        {
            parent.AddView(MakeEmpty("没有可用的音轨"));
            return;
        }
        foreach (var track in tracks)
        {
            var id = track.Id;
            parent.AddView(MakeRow(track.Name, track.Detail, track.IsSelected, isAuto: false, enabled: true,
                () =>
                {
                    model.SelectAudioTrack(id);
                    popup?.Dismiss();
                }));
        }
    }

    private void AddSubtitleSection(LinearLayout parent, ref View selectedRow)
    {
        var subs = model.Subtitles;
        if (opening || subs is null || subs.Status == SubtitleLoadStatus.Loading)
        {
            var percent = (int)Math.Clamp(Math.Round((subs?.LoadProgress ?? 0) * 100), 0, 100);
            parent.AddView(MakeHeader("字幕", null));
            parent.AddView(MakeEmpty($"正在读取字幕 {percent}%"));
            return;
        }
        if (subs.Status == SubtitleLoadStatus.Failed)
        {
            parent.AddView(MakeHeader("字幕", null));
            parent.AddView(MakeEmpty("字幕读取失败"));
            return;
        }
        if (subs.Status == SubtitleLoadStatus.NoCandidates)
        {
            parent.AddView(MakeHeader("字幕", null));
            parent.AddView(MakeEmpty("没有可用的字幕"));
            if (addSubtitle is not null)
                parent.AddView(MakeAddSubtitleRow(addSubtitle));
            return;
        }

        var items = subs.TrackItems;
        var english = items.Where(i => !i.IsDisplayOnly).ToArray();
        var chinese = items.Where(i => i.IsDisplayOnly).ToArray();

        if (english.Length > 0)
        {
            parent.AddView(MakeHeader("英文字幕", "可以查词和翻译"));
            foreach (var item in english)
            {
                var id = item.Id;
                var row = MakeRow(item.Name, FormatDetail(item), item.IsSelected, item.IsAuto, item.IsEnabled,
                    () =>
                    {
                        model.SelectSubtitleTrack(id);
                        popup?.Dismiss();
                    });
                if (item.IsSelected)
                    selectedRow = row;
                parent.AddView(row);
            }
        }
        if (chinese.Length > 0)
        {
            parent.AddView(MakeHeader("中文字幕", "只显示"));
            foreach (var item in chinese)
            {
                var id = item.Id;
                var row = MakeRow(item.Name, FormatDetail(item), item.IsSelected, item.IsAuto, item.IsEnabled,
                    () =>
                    {
                        model.SelectSubtitleTrack(id);
                        popup?.Dismiss();
                    });
                if (item.IsSelected)
                    selectedRow = row;
                parent.AddView(row);
            }
        }
        if (english.Length == 0 && chinese.Length == 0)
        {
            parent.AddView(MakeHeader("字幕", null));
            parent.AddView(MakeEmpty("没有可用的字幕"));
        }

        if (subs.CanUseOriginalAssStyle && subs.SelectedTrack is { Track.IsExternal: false })
        {
            var row = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            row.SetGravity(GravityFlags.CenterVertical);
            row.SetPadding(Dp(12), Dp(10), Dp(12), Dp(6));
            var label = ControlHelpers.Text(context, "ASS 字幕样式", TextRole.Body);
            label.SetTextColor(Palette.SecondaryText);
            row.AddView(label, new LinearLayout.LayoutParams(0, LayoutParams.WrapContent, 1f));
            var seg = new SegmentedControl(context);
            seg.SetOptions(["学习", "原样"], subs.IsOriginalAssStyle ? 1 : 0);
            seg.SelectionChanged += (_, index) =>
            {
                var wantOriginal = index == 1;
                if (subs.IsOriginalAssStyle != wantOriginal)
                    model.ToggleOriginalAssStyle();
            };
            row.AddView(seg, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent));
            parent.AddView(row);
        }

        if (addSubtitle is not null)
            parent.AddView(MakeAddSubtitleRow(addSubtitle));
    }

    private View MakeAddSubtitleRow(Action onClick)
    {
        var container = new LinearLayout(context) { Orientation = Orientation.Vertical };
        var divider = new View(context);
        divider.SetBackgroundColor(Palette.Divider);
        container.AddView(divider, new LinearLayout.LayoutParams(LayoutParams.MatchParent, Dp(1))
        {
            TopMargin = Dp(6)
        });

        var row = new LinearLayout(context)
        {
            Orientation = Orientation.Horizontal,
            Clickable = true,
            Focusable = true,
            ContentDescription = "添加字幕文件"
        };
        row.SetGravity(GravityFlags.CenterVertical);
        row.SetPadding(Dp(12), 0, Dp(12), 0);
        var press = new StateListDrawable();
        press.AddState([global::Android.Resource.Attribute.StatePressed],
            ControlHelpers.Shape(context, Palette.Fill, 10));
        press.AddState([], new ColorDrawable(Color.Transparent));
        row.Background = press;
        row.Click += (_, _) =>
        {
            popup?.Dismiss();
            onClick();
        };

        var icon = new ImageView(context) { ImportantForAccessibility = ImportantForAccessibility.No };
        icon.SetImageResource(Resource.Drawable.ic_file);
        icon.SetColorFilter(Palette.Text);
        var iconSize = Dp(18);
        row.AddView(icon, new LinearLayout.LayoutParams(iconSize, iconSize)
        {
            RightMargin = Dp(10)
        });

        var label = ControlHelpers.Text(context, "添加字幕文件", TextRole.Body);
        TextStyles.ApplyFont(label, 15, 400);
        label.SetTextColor(Palette.Text);
        row.AddView(label, new LinearLayout.LayoutParams(0, LayoutParams.WrapContent, 1f));

        var hint = ControlHelpers.Text(context, "srt、ass", TextRole.FaintCaption);
        row.AddView(hint, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
        {
            LeftMargin = Dp(8)
        });

        container.AddView(row, new LinearLayout.LayoutParams(LayoutParams.MatchParent, Dp(48)));
        return container;
    }

    private static string FormatDetail(SubtitleTrackItem item)
    {
        var detail = item.Detail;
        if (detail.StartsWith("SRT · 外挂", StringComparison.Ordinal))
            detail = "外挂 SRT" + detail["SRT · 外挂".Length..];
        else if (detail.StartsWith("ASS · 外挂", StringComparison.Ordinal))
            detail = "外挂 ASS" + detail["ASS · 外挂".Length..];
        else if (detail.StartsWith("SSA · 外挂", StringComparison.Ordinal))
            detail = "外挂 SSA" + detail["SSA · 外挂".Length..];

        return string.IsNullOrEmpty(item.Badge) ? detail
            : string.IsNullOrEmpty(detail) ? item.Badge
            : $"{detail} · {item.Badge}";
    }

    private View MakeHeader(string title, string? hint)
    {
        var row = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        row.SetGravity(GravityFlags.Bottom);
        row.SetPadding(Dp(12), Dp(landscape || tablet ? 6 : 10), Dp(12), Dp(landscape || tablet ? 2 : 4));

        var main = ControlHelpers.Text(context, title, TextRole.ButtonSmall);
        TextStyles.ApplyFont(main, 13, 700);
        main.SetTextColor(Palette.Text);
        row.AddView(main);

        if (!string.IsNullOrEmpty(hint))
        {
            var note = ControlHelpers.Text(context, hint, TextRole.FaintCaption);
            row.AddView(note, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
            {
                LeftMargin = Dp(8)
            });
        }
        return row;
    }

    private View MakeEmpty(string text)
    {
        var label = ControlHelpers.Text(context, text, TextRole.Body);
        label.SetTextColor(Palette.FaintText);
        label.SetPadding(Dp(12), Dp(10), Dp(12), Dp(14));
        return label;
    }

    private View MakeRow(string name, string detail, bool selected, bool isAuto, bool enabled, Action click)
    {
        var row = new FrameLayout(context)
        {
            Clickable = enabled,
            Focusable = enabled,
            Alpha = enabled ? 1f : 0.4f,
            ContentDescription = selected ? $"{name}，已选中" : name
        };
        row.LayoutParameters = new LinearLayout.LayoutParams(LayoutParams.MatchParent, Dp(48));

        if (selected)
        {
            var bar = new View(context) { Background = ControlHelpers.Shape(context, Palette.Accent, 3) };
            row.AddView(bar, new FrameLayout.LayoutParams(Dp(3), Dp(18), GravityFlags.Left | GravityFlags.CenterVertical));
        }

        var inner = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        inner.SetGravity(GravityFlags.CenterVertical);
        inner.SetPadding(Dp(12), 0, Dp(12), 0);

        var title = ControlHelpers.Text(context, name, selected ? TextRole.BodyStrong : TextRole.Body);
        TextStyles.ApplyFont(title, 15, selected ? 600 : 400);
        title.SetTextColor(selected ? Palette.White : Palette.SecondaryText);
        title.SetSingleLine();
        title.Ellipsize = TextUtils.TruncateAt.End;
        inner.AddView(title, new LinearLayout.LayoutParams(0, LayoutParams.WrapContent, 1f));

        if (isAuto)
        {
            var badge = ControlHelpers.Text(context, "自动", TextRole.Badge);
            badge.SetTextColor(Palette.SecondaryText);
            badge.Background = ControlHelpers.Shape(context, Palette.FillSecondary, Dimens.PillRadius);
            badge.SetPadding(Dp(8), Dp(2), Dp(8), Dp(2));
            inner.AddView(badge, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
            {
                LeftMargin = Dp(8)
            });
        }

        if (!string.IsNullOrEmpty(detail))
        {
            var note = ControlHelpers.Text(context, detail, TextRole.FaintCaption);
            note.SetSingleLine();
            note.Ellipsize = TextUtils.TruncateAt.End;
            inner.AddView(note, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
            {
                LeftMargin = Dp(8)
            });
        }

        row.AddView(inner, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        if (enabled)
        {
            var press = new StateListDrawable();
            press.AddState([global::Android.Resource.Attribute.StatePressed],
                ControlHelpers.Shape(context, Palette.Fill, 10));
            press.AddState([], new ColorDrawable(Color.Transparent));
            row.Background = press;
            row.Click += (_, _) => click();
        }
        return row;
    }

    private int Dp(float value) => Dimens.Dp(context, value);
}
