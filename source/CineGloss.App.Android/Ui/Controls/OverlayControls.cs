using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Views.Accessibility;
using Android.Widget;
using CineGloss.App.Android.Ui.Theme;

namespace CineGloss.App.Android.Ui.Controls;

public sealed class Dialog : FrameLayout
{
    private readonly LinearLayout card;
    private readonly TextView title;
    private readonly TextView message;
    private readonly LinearLayout actions;

    public Dialog(Context context) : base(context)
    {
        SetBackgroundColor(Palette.Scrim);
        Clickable = true;
        Focusable = true;

        card = new LinearLayout(context) { Orientation = Orientation.Vertical };
        card.SetPadding(Dimens.Dp(context, Dimens.Space20), Dimens.Dp(context, Dimens.Space20),
            Dimens.Dp(context, Dimens.Space20), Dimens.Dp(context, Dimens.Space16));
        card.SetBackground(ControlHelpers.Panel(context));
        card.Elevation = Dimens.Dp(context, Dimens.Space12);
        card.ContentDescription = "对话框";
        title = ControlHelpers.Text(context, string.Empty, TextRole.DialogTitle);
        message = ControlHelpers.Text(context, string.Empty, TextRole.Body);
        message.SetTextColor(Palette.SecondaryText);
        actions = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        actions.SetGravity(GravityFlags.Right);
        var cardParams = new FrameLayout.LayoutParams(Math.Min(Dimens.Dp(context, Dimens.DialogWidth), (context.Resources?.DisplayMetrics?.WidthPixels ?? int.MaxValue) - Dimens.Dp(context, Dimens.Space32)), LayoutParams.WrapContent, GravityFlags.Center);
        AddView(card, cardParams);
        card.AddView(title);
        card.AddView(message, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, Dimens.Space12)
        });
        card.AddView(actions, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, Dimens.Space20)
        });
        SetAccessibilityDelegate(new DialogAccessibilityDelegate());
    }

    public void SetContent(string titleText, string messageText)
    {
        title.Text = titleText;
        message.Text = messageText;
        title.Visibility = string.IsNullOrEmpty(titleText) ? ViewStates.Gone : ViewStates.Visible;
        message.Visibility = string.IsNullOrEmpty(messageText) ? ViewStates.Gone : ViewStates.Visible;
        if (message.LayoutParameters is LinearLayout.LayoutParams parameters)
        {
            parameters.TopMargin = string.IsNullOrEmpty(titleText) ? 0 : Dimens.Dp(Context!, Dimens.Space12);
            message.LayoutParameters = parameters;
        }
        ContentDescription = string.Join("，", new[] { titleText, messageText }.Where(text => text.Length > 0));
    }

    public CheckBox AddCheckBox(string label)
    {
        var item = new CheckBox(Context!) { Text = label };
        TextStyles.Apply(item, TextRole.Body);
        item.ButtonTintList = new global::Android.Content.Res.ColorStateList(
            [[global::Android.Resource.Attribute.StateChecked], []], [Palette.Accent, Palette.SecondaryText]);
        card.AddView(item, card.IndexOfChild(actions), new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(Context!, Dimens.Space12)
        });
        return item;
    }

    public void AddBodyView(View view, float topMarginDp = Dimens.Space12)
    {
        card.AddView(view, card.IndexOfChild(actions), new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(Context!, topMarginDp)
        });
    }

    public void AddAction(PillButton button)
    {
        actions.AddView(button, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
        {
            LeftMargin = Dimens.Dp(Context!, Dimens.Space8)
        });
    }

    /// <summary>Puts a view under the message; both scroll together so the buttons stay on screen.</summary>
    public void SetBody(View body)
    {
        var context = Context!;
        var top = ((LinearLayout.LayoutParams)message.LayoutParameters!).TopMargin;
        var index = card.IndexOfChild(message);
        card.RemoveView(message);
        var column = new LinearLayout(context) { Orientation = Orientation.Vertical };
        column.AddView(message, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
        column.AddView(body, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
        var scroll = new ScrollView(context);
        scroll.AddView(column);
        card.AddView(scroll, index, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent, 1f)
        {
            TopMargin = top
        });
        var parameters = (FrameLayout.LayoutParams)card.LayoutParameters!;
        parameters.TopMargin = parameters.BottomMargin = Dimens.Dp(context, Dimens.Space32);
        card.LayoutParameters = parameters;
    }

    private sealed class DialogAccessibilityDelegate : View.AccessibilityDelegate
    {
        public override void OnInitializeAccessibilityNodeInfo(View? host, AccessibilityNodeInfo? info)
        {
            if (host is null || info is null)
            {
                return;
            }

            base.OnInitializeAccessibilityNodeInfo(host, info);
            info.ClassName = Java.Lang.Class.FromType(typeof(global::Android.App.Dialog)).Name;
        }
    }
}

public sealed class FullPageSheet : FrameLayout
{
    private readonly FrameLayout content;
    private readonly TextView title;

    public FullPageSheet(Context context) : base(context)
    {
        SetBackgroundColor(Palette.Scrim);
        Clickable = true;
        var panel = new LinearLayout(context) { Orientation = Orientation.Vertical };
        panel.SetBackground(ControlHelpers.Shape(context, Palette.PanelBackground, Dimens.ControlRadius));
        title = ControlHelpers.Text(context, string.Empty, TextRole.SectionTitle);
        title.SetPadding(Dimens.Dp(context, Dimens.Space16), Dimens.Dp(context, Dimens.Space14),
            Dimens.Dp(context, Dimens.Space16), Dimens.Dp(context, Dimens.Space8));
        content = new FrameLayout(context);
        panel.AddView(title);
        panel.AddView(content, new LinearLayout.LayoutParams(LayoutParams.MatchParent, 0, 1f));
        var heightPixels = context.Resources?.DisplayMetrics?.HeightPixels ?? 0;
        AddView(panel, new FrameLayout.LayoutParams(LayoutParams.MatchParent,
            (int)(heightPixels * Dimens.TranslationSheetHeightRatio), GravityFlags.Bottom));
        ContentDescription = "面板";
    }

    public void SetTitle(string value)
    {
        title.Text = value;
        ContentDescription = value;
    }

    public void SetContent(View view)
    {
        content.RemoveAllViews();
        content.AddView(view, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
    }
}

public sealed record PopupMenuEntry(string Label, bool Enabled = true, bool SeparatorBefore = false);

public sealed class PopupMenu : LinearLayout
{
    private readonly List<(FrameLayout Row, View Indicator, TextView Label, bool Enabled)> items = [];
    private int selectedIndex;

    public PopupMenu(Context context) : base(context)
    {
        Orientation = Orientation.Vertical;
        SetPadding(Dimens.Dp(context, Dimens.Space6), Dimens.Dp(context, Dimens.Space6),
            Dimens.Dp(context, Dimens.Space6), Dimens.Dp(context, Dimens.Space6));
        Background = ControlHelpers.Shape(context, Palette.MenuBackground, Dimens.ListRadius);
        Elevation = Dimens.Dp(context, Dimens.Space12);
        ContentDescription = "菜单";
    }

    public event EventHandler<int>? ItemSelected;

    public void SetItems(IReadOnlyList<string> labels, int selected = 0)
    {
        var entries = new PopupMenuEntry[labels.Count];
        for (var i = 0; i < labels.Count; i++)
            entries[i] = new PopupMenuEntry(labels[i]);
        SetEntries(entries, labels.Count == 0 ? -1 : Math.Clamp(selected, 0, labels.Count - 1));
    }

    public void SetEntries(IReadOnlyList<PopupMenuEntry> entries, int selected = -1)
    {
        RemoveAllViews();
        items.Clear();
        selectedIndex = selected >= 0 && selected < entries.Count ? selected : -1;
        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            if (entry.SeparatorBefore && index > 0)
            {
                var divider = new View(Context!);
                divider.SetBackgroundColor(Palette.Divider);
                AddView(divider, new LinearLayout.LayoutParams(LayoutParams.MatchParent, Dimens.Dp(Context!, Dimens.Hairline))
                {
                    LeftMargin = Dimens.Dp(Context!, Dimens.Space10),
                    RightMargin = Dimens.Dp(Context!, Dimens.Space10),
                    TopMargin = Dimens.Dp(Context!, Dimens.Space4),
                    BottomMargin = Dimens.Dp(Context!, Dimens.Space4)
                });
            }

            var itemIndex = index;
            var row = new FrameLayout(Context!)
            {
                Clickable = entry.Enabled,
                Focusable = entry.Enabled,
                Enabled = entry.Enabled,
                Alpha = entry.Enabled ? 1f : 0.45f,
                ContentDescription = entry.Label
            };
            var press = new StateListDrawable();
            if (entry.Enabled)
            {
                press.AddState([global::Android.Resource.Attribute.StatePressed],
                    ControlHelpers.Shape(Context!, Palette.Fill, 9));
            }
            press.AddState([], new ColorDrawable(Color.Transparent));
            row.Background = press;

            var indicator = new View(Context!)
            {
                Background = ControlHelpers.Shape(Context!, Palette.Accent, 3)
            };
            row.AddView(indicator, new FrameLayout.LayoutParams(
                Dimens.Dp(Context!, 3), Dimens.Dp(Context!, 18), GravityFlags.Left | GravityFlags.CenterVertical));

            var label = ControlHelpers.Text(Context!, entry.Label, TextRole.Body);
            label.Gravity = GravityFlags.Left | GravityFlags.CenterVertical;
            label.SetPadding(Dimens.Dp(Context!, Dimens.Space12), 0, Dimens.Dp(Context!, Dimens.Space12), 0);
            row.AddView(label, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));

            if (entry.Enabled)
            {
                row.Click += (_, _) =>
                {
                    if (selectedIndex >= 0)
                        selectedIndex = itemIndex;
                    ItemSelected?.Invoke(this, itemIndex);
                };
            }
            items.Add((row, indicator, label, entry.Enabled));
            AddView(row, new LinearLayout.LayoutParams(LayoutParams.MatchParent, Dimens.Dp(Context!, Dimens.Space48)));
        }
        UpdateSelection();
    }

    private void UpdateSelection()
    {
        for (var index = 0; index < items.Count; index++)
        {
            var (row, indicator, label, enabled) = items[index];
            var selected = selectedIndex >= 0 && index == selectedIndex;
            indicator.Visibility = selected ? ViewStates.Visible : ViewStates.Invisible;
            TextStyles.ApplyFont(label, 14, selected ? 600 : 400);
            label.SetTextColor(!enabled ? Palette.FaintText : selected ? Palette.White : selectedIndex < 0 ? Palette.Text : Palette.SecondaryText);
            row.ContentDescription = selected ? $"{label.Text}，已选中" : label.Text;
        }
    }
}

public sealed class Toast : TextView
{
    private readonly Java.Lang.IRunnable hideAction;
    private bool showing;
    private string? pending;

    public Toast(Context context) : base(context)
    {
        TextStyles.Apply(this, TextRole.ButtonSmall);
        SetPadding(Dimens.Dp(context, Dimens.Space18), Dimens.Dp(context, Dimens.Space10),
            Dimens.Dp(context, Dimens.Space18), Dimens.Dp(context, Dimens.Space10));
        Background = ControlHelpers.Shape(context, Palette.Frosted, Dimens.PillRadius);
        Gravity = GravityFlags.Center;
        ContentDescription = "提示";
        Alpha = 0;
        hideAction = new HideRunnable(this);
    }

    public void Show(string value)
    {
        RemoveCallbacks(hideAction);
        pending = null;
        showing = true;
        Text = value;
        ContentDescription = value;
        Alpha = 1;
        PostDelayed(hideAction, 2500);
    }

    public void ShowWhenIdle(string value)
    {
        if (!showing)
        {
            Show(value);
            return;
        }
        pending = value;
    }

    private void OnHide()
    {
        if (pending is { } next)
        {
            Show(next);
            return;
        }
        showing = false;
        Alpha = 0;
    }

    protected override void OnDetachedFromWindow()
    {
        RemoveCallbacks(hideAction);
        pending = null;
        showing = false;
        base.OnDetachedFromWindow();
    }

    private sealed class HideRunnable(Toast owner) : Java.Lang.Object, Java.Lang.IRunnable
    {
        public void Run() => owner.OnHide();
    }
}

public sealed class Banner : LinearLayout
{
    private readonly View indicator;
    private readonly TextView text;
    private readonly PillButton action;

    public Banner(Context context) : base(context)
    {
        Orientation = Orientation.Horizontal;
        SetGravity(GravityFlags.CenterVertical);
        SetPadding(Dimens.Dp(context, Dimens.Space12), Dimens.Dp(context, Dimens.Space8),
            Dimens.Dp(context, Dimens.Space8), Dimens.Dp(context, Dimens.Space8));
        Background = ControlHelpers.Shape(context, Palette.Fill, Dimens.CardRadius);
        var dotSize = Dimens.Dp(context, Dimens.Space8);
        indicator = new View(context);
        AddView(indicator, new LinearLayout.LayoutParams(dotSize, dotSize)
        {
            RightMargin = Dimens.Dp(context, Dimens.Space8)
        });
        text = ControlHelpers.Text(context, string.Empty, TextRole.Caption);
        AddView(text, new LinearLayout.LayoutParams(0, LayoutParams.WrapContent, 1f));
        action = new PillButton(context) { Tone = ButtonTone.Text };
        action.SetButtonEnabled(false);
        AddView(action);
        ContentDescription = "状态提示";
    }

    public PillButton Action => action;

    public void SetStatus(string message, Color color, string? actionLabel = null)
    {
        text.Text = message;
        indicator.SetBackground(ControlHelpers.Shape(Context!, color, Dimens.PillRadius));
        action.Label = actionLabel ?? string.Empty;
        action.Visibility = string.IsNullOrEmpty(actionLabel) ? ViewStates.Gone : ViewStates.Visible;
        action.SetButtonEnabled(!string.IsNullOrEmpty(actionLabel));
        ContentDescription = string.IsNullOrEmpty(actionLabel) ? message : $"{message}，{actionLabel}";
    }
}

/// <summary>The notice above a browse page: an icon, one line and a white button, optionally closable.</summary>
public sealed class NoticeBanner : LinearLayout
{
    private const float BannerHeight = 52;
    private readonly ImageView icon;
    private readonly TextView text;
    private readonly PillButton action;
    private readonly IconButton close;

    public NoticeBanner(Context context) : base(context)
    {
        Orientation = Orientation.Horizontal;
        SetGravity(GravityFlags.CenterVertical);
        SetMinimumHeight(Dimens.Dp(context, BannerHeight));
        var iconSize = Dimens.Dp(context, Dimens.Space18);
        icon = new ImageView(context) { ImportantForAccessibility = ImportantForAccessibility.No };
        AddView(icon, new LinearLayout.LayoutParams(iconSize, iconSize)
        {
            RightMargin = Dimens.Dp(context, Dimens.Space10)
        });
        text = ControlHelpers.Text(context, string.Empty, TextRole.Body);
        TextStyles.ApplyFont(text, 13, 400);
        AddView(text, new LinearLayout.LayoutParams(0, LayoutParams.WrapContent, 1f));
        action = new PillButton(context) { Tone = ButtonTone.Primary, Compact = true };
        action.SetPadding(Dimens.Dp(context, Dimens.Space14), 0, Dimens.Dp(context, Dimens.Space14), 0);
        AddView(action, new LinearLayout.LayoutParams(LayoutParams.WrapContent, Dimens.Dp(context, 36))
        {
            LeftMargin = Dimens.Dp(context, Dimens.Space10)
        });
        close = new IconButton(context);
        close.SetIcon(Resource.Drawable.ic_x, "关闭");
        close.SetIconSize(Dimens.Space18);
        close.SetIconColor(Palette.SecondaryText);
        var touch = Dimens.Dp(context, Dimens.IconButtonSize);
        AddView(close, new LinearLayout.LayoutParams(touch, touch) { LeftMargin = Dimens.Dp(context, Dimens.Space4) });
        ContentDescription = "状态提示";
    }

    public PillButton Action => action;
    public IconButton Close => close;

    /// <summary>A closable banner keeps the close button flush with its edges, so the padding shrinks around it.</summary>
    public void SetStatus(string message, int iconResource, Color surface, string actionLabel, bool closable = false)
    {
        var context = Context!;
        Background = ControlHelpers.Shape(context, surface, Dimens.InputRadius);
        var vertical = Dimens.Dp(context, closable ? Dimens.Space2 : Dimens.Space8);
        SetPadding(Dimens.Dp(context, Dimens.Space14), vertical, closable ? 0 : Dimens.Dp(context, Dimens.Space8), vertical);
        icon.SetImageResource(iconResource);
        icon.SetColorFilter(Palette.Text);
        text.Text = message;
        action.Label = actionLabel;
        close.Visibility = closable ? ViewStates.Visible : ViewStates.Gone;
        ContentDescription = $"{message}，{actionLabel}";
    }
}

public sealed class SkeletonBlock : FrameLayout
{
    private readonly View highlight;
    private readonly LinearLayout content;

    public SkeletonBlock(Context context) : base(context)
    {
        Background = ControlHelpers.Shape(context, Palette.SkeletonBase, Dimens.CardRadius);
        ClipToOutline = true;
        content = new LinearLayout(context) { Orientation = Orientation.Vertical };
        content.SetPadding(Dimens.Dp(context, Dimens.Space12), Dimens.Dp(context, Dimens.Space12),
            Dimens.Dp(context, Dimens.Space12), Dimens.Dp(context, Dimens.Space12));
        AddView(content, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        highlight = new View(context);
        highlight.SetBackground(new GradientDrawable(GradientDrawable.Orientation.LeftRight,
            [Color.Transparent, Palette.SkeletonHighlight, Color.Transparent]));
        AddView(highlight, new FrameLayout.LayoutParams(Dimens.Dp(context, Dimens.SkeletonShimmerWidth), LayoutParams.MatchParent, GravityFlags.Left));
        ContentDescription = "正在加载";
    }

    public void AddLine(float widthFraction = 0.7f, float height = 14)
    {
        var line = new View(Context!);
        line.SetBackground(ControlHelpers.Shape(Context!, Palette.FillSecondary, Dimens.PillRadius));
        var parameters = new LinearLayout.LayoutParams(LayoutParams.MatchParent, Dimens.Dp(Context!, height))
        {
            BottomMargin = Dimens.Dp(Context!, Dimens.Space8)
        };
        line.LayoutParameters = parameters;
        line.ScaleX = Math.Clamp(widthFraction, 0.1f, 1f);
        line.TranslationX = (Dimens.Dp(Context!, Dimens.Space12) * (1f - Math.Clamp(widthFraction, 0.1f, 1f))) / 2f;
        content.AddView(line);
    }

    protected override void OnAttachedToWindow()
    {
        base.OnAttachedToWindow();
        highlight.Visibility = Motion.Enabled ? ViewStates.Visible : ViewStates.Gone;
        AnimateHighlight();
    }

    private void AnimateHighlight()
    {
        // With animations off a zero-length animation would restart itself without pause.
        if (Width == 0 || Height == 0 || !Motion.Enabled)
            return;
        highlight.TranslationX = -highlight.Width;
        highlight.Animate()!
            .TranslationX(Width)
            .SetDuration((long)Dimens.SkeletonShimmerDuration)
            .WithEndAction(new ShimmerRepeat(this));
    }

    private sealed class ShimmerRepeat(SkeletonBlock owner) : Java.Lang.Object, Java.Lang.IRunnable
    {
        public void Run() => owner.AnimateHighlight();
    }
}

public sealed class Spinner : FrameLayout
{
    public Spinner(Context context) : base(context)
    {
        var size = Dimens.Dp(context, Dimens.SpinnerSize);
        var progress = new ProgressBar(context) { Indeterminate = true };
        progress.IndeterminateTintList = global::Android.Content.Res.ColorStateList.ValueOf(Palette.Accent);
        AddView(progress, new FrameLayout.LayoutParams(size, size, GravityFlags.Center));
        ContentDescription = "正在加载";
    }
}

public sealed class EmptyState : LinearLayout
{
    private readonly TextView title;
    private readonly TextView description;
    private readonly LinearLayout actions;

    public EmptyState(Context context) : base(context)
    {
        Orientation = Orientation.Vertical;
        SetGravity(GravityFlags.Center);
        SetPadding(Dimens.Dp(context, Dimens.Space24), Dimens.Dp(context, Dimens.Space24),
            Dimens.Dp(context, Dimens.Space24), Dimens.Dp(context, Dimens.Space24));
        title = ControlHelpers.Text(context, string.Empty, TextRole.SectionTitle);
        title.Gravity = GravityFlags.Center;
        description = ControlHelpers.Text(context, string.Empty, TextRole.Body);
        description.Gravity = GravityFlags.Center;
        description.SetTextColor(Palette.SecondaryText);
        actions = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        actions.SetGravity(GravityFlags.Center);
        AddView(title);
        AddView(description, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, Dimens.Space8)
        });
        AddView(actions, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, Dimens.Space16)
        });
        ContentDescription = "空白状态";
    }

    public void SetContent(string titleText, string? descriptionText)
    {
        title.Text = titleText;
        description.Text = descriptionText;
        description.Visibility = string.IsNullOrEmpty(descriptionText) ? ViewStates.Gone : ViewStates.Visible;
        ContentDescription = string.IsNullOrEmpty(descriptionText) ? titleText : $"{titleText}，{descriptionText}";
    }

    public void AddAction(PillButton button)
    {
        actions.AddView(button, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
        {
            LeftMargin = Dimens.Dp(Context!, Dimens.Space4),
            RightMargin = Dimens.Dp(Context!, Dimens.Space4)
        });
    }
}

public sealed class SectionHeader : LinearLayout
{
    private readonly TextView title;
    private readonly TextView trailing;

    public SectionHeader(Context context) : base(context)
    {
        Orientation = Orientation.Horizontal;
        SetGravity(GravityFlags.CenterVertical);
        title = ControlHelpers.Text(context, string.Empty, TextRole.SectionTitle);
        trailing = ControlHelpers.Text(context, string.Empty, TextRole.Caption);
        AddView(title, new LinearLayout.LayoutParams(0, LayoutParams.WrapContent, 1f));
        AddView(trailing);
        ContentDescription = "分区标题";
    }

    public void SetContent(string titleText, string? trailingText = null)
    {
        title.Text = titleText;
        trailing.Text = trailingText;
        trailing.Visibility = string.IsNullOrEmpty(trailingText) ? ViewStates.Gone : ViewStates.Visible;
        ContentDescription = string.IsNullOrEmpty(trailingText) ? titleText : $"{titleText}，{trailingText}";
    }
}

public sealed class StepIndicator : LinearLayout
{
    public StepIndicator(Context context) : base(context)
    {
        Orientation = Orientation.Horizontal;
        ImportantForAccessibility = ImportantForAccessibility.Yes;
    }

    public void SetStep(int activeStep, int totalSteps = 3)
    {
        RemoveAllViews();
        ContentDescription = $"连接步骤，第 {activeStep} 步，共 {totalSteps} 步";
        for (var index = 1; index <= totalSteps; index++)
        {
            var segment = new View(Context!);
            segment.Background = ControlHelpers.Shape(Context!,
                index <= activeStep ? Palette.Accent : Palette.FillSecondary, Dimens.Space4);
            var position = new LinearLayout.LayoutParams(0, Dimens.Dp(Context!, Dimens.Space4), 1);
            if (index < totalSteps)
                position.MarginEnd = Dimens.Dp(Context!, Dimens.Space6);
            AddView(segment, position);
        }
    }
}

public sealed class CardMenu(View anchor, PopupMenu menu, bool showAbove) : Java.Lang.Object
{
    public void Show()
    {
        var popup = new PopupWindow(menu, Math.Max(anchor.Width, Dimens.Dp(anchor.Context!, Dimens.PopupMinWidth)),
            ViewGroup.LayoutParams.WrapContent, true)
        {
            OutsideTouchable = true,
            Elevation = Dimens.Dp(anchor.Context!, Dimens.Space12)
        };
        popup.SetBackgroundDrawable(new ColorDrawable(Color.Transparent));
        if (showAbove)
            popup.ShowAsDropDown(anchor, 0, -anchor.Height - Dimens.Dp(anchor.Context!, Dimens.Space6), GravityFlags.Top | GravityFlags.Left);
        else
            popup.ShowAsDropDown(anchor, 0, Dimens.Dp(anchor.Context!, Dimens.Space6), GravityFlags.Left);
    }
}
