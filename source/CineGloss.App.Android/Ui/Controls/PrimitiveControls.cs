using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Theme;

namespace CineGloss.App.Android.Ui.Controls;

public enum ButtonTone
{
    Primary,
    Secondary,
    Text,
    Accent,
    Danger,
    Sort,
    Quiet,
}

public sealed class PillButton : FrameLayout
{
    private readonly TextView label;
    private readonly ImageView icon;
    private readonly LinearLayout content;
    private bool compact;
    private bool iconOnly;
    private readonly ProgressBar progress;
    private ButtonTone tone = ButtonTone.Primary;
    private bool enabledByCaller = true;
    private int? iconResourceId;
    private string labelText = string.Empty;

    public PillButton(Context context) : base(context)
    {
        content = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        content.SetGravity(GravityFlags.Center);
        icon = new ImageView(context) { Visibility = ViewStates.Gone };
        label = ControlHelpers.Text(context, string.Empty, TextRole.Button);
        label.Gravity = GravityFlags.Center;
        label.SetSingleLine();
        content.AddView(icon);
        content.AddView(label, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent));
        AddView(content, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent, GravityFlags.Center));

        progress = new ProgressBar(context) { Indeterminate = true, Visibility = ViewStates.Gone };
        var progressSize = Dimens.Dp(context, Dimens.Space18);
        content.AddView(progress, 0, new LinearLayout.LayoutParams(progressSize, progressSize)
        {
            RightMargin = Dimens.Dp(context, Dimens.Space8)
        });
        LayoutParameters = new ViewGroup.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent);
        Clickable = true;
        Focusable = true;
        ContentDescription = "按钮";
        ControlHelpers.AddPressFeedback(this);
        ApplySize();
        ApplyTone();
    }

    public bool Compact
    {
        get => compact;
        set { compact = value; ApplySize(); ApplyTone(); }
    }

    /// <summary>Hides the label to save width; the label stays the accessible name.</summary>
    public void SetIconOnly(bool value)
    {
        if (iconOnly == value)
            return;
        iconOnly = value;
        label.Visibility = value ? ViewStates.Gone : ViewStates.Visible;
        ApplySize();
    }

    public void SetIcon(int? resourceId)
    {
        iconResourceId = resourceId;
        icon.Visibility = resourceId.HasValue && !IsLoading ? ViewStates.Visible : ViewStates.Gone;
        icon.SetImageResource(resourceId.GetValueOrDefault());
    }

    private void ApplySize()
    {
        var context = Context!;
        var sort = tone == ButtonTone.Sort;
        var size = Dimens.Dp(context, sort ? Dimens.Space16 : Dimens.Space18);
        var gap = Dimens.Dp(context, Dimens.Space8);
        var padding = Dimens.Dp(context, sort ? Dimens.Space14 : Dimens.Space20);
        SetPadding(padding, 0, padding, 0);
        SetMinimumHeight(Dimens.Dp(context, sort ? Dimens.SortButtonHeight : compact ? Dimens.CompactButtonHeight : Dimens.ButtonHeight));
        TextStyles.Apply(label, sort || compact ? TextRole.ButtonSmall : TextRole.Button);
        var parameters = new LinearLayout.LayoutParams(size, size);
        if (iconOnly) parameters.LeftMargin = parameters.RightMargin = 0;
        else if (sort) parameters.LeftMargin = gap;
        else parameters.RightMargin = gap;
        content.RemoveView(icon);
        content.AddView(icon, sort ? content.ChildCount : 1, parameters);
    }

    public string Label
    {
        get => labelText;
        set
        {
            labelText = value;
            label.Text = value;
            ContentDescription = value;
        }
    }

    public void SetLabelGravity(GravityFlags gravity) => label.Gravity = gravity;

    public ButtonTone Tone
    {
        get => tone;
        set
        {
            tone = value;
            ApplySize();
            ApplyTone();
        }
    }

    public bool IsLoading { get; private set; }

    public void SetLoading(bool loading)
    {
        IsLoading = loading;
        progress.Visibility = loading ? ViewStates.Visible : ViewStates.Gone;
        icon.Visibility = !loading && iconResourceId.HasValue ? ViewStates.Visible : ViewStates.Gone;
        label.Alpha = loading ? 0.72f : 1f;
        base.Enabled = enabledByCaller && !loading;
        ApplyTone();
    }

    public void SetButtonEnabled(bool enabled)
    {
        enabledByCaller = enabled;
        base.Enabled = enabled && !IsLoading;
        ApplyTone();
    }

    private void ApplyTone()
    {
        var background = tone switch
        {
            ButtonTone.Primary => Palette.Text,
            ButtonTone.Secondary => Palette.FillSecondary,
            ButtonTone.Text or ButtonTone.Quiet => Color.Transparent,
            ButtonTone.Sort => Palette.Fill,
            ButtonTone.Accent => Palette.Accent,
            ButtonTone.Danger => Palette.DangerSurface,
            _ => Palette.FillSecondary,
        };
        var foreground = tone switch
        {
            ButtonTone.Primary => Palette.Background,
            ButtonTone.Accent => Palette.White,
            ButtonTone.Danger => Palette.DangerText,
            ButtonTone.Quiet => Palette.SecondaryText,
            _ => Palette.Text,
        };
        Background = ControlHelpers.Shape(Context!, background, Dimens.PillRadius);
        label.SetTextColor(foreground);
        icon.SetColorFilter(foreground);
        progress.IndeterminateTintList = global::Android.Content.Res.ColorStateList.ValueOf(foreground);
        Alpha = base.Enabled ? 1f : 0.5f;
    }
}

public sealed class IconButton : FrameLayout
{
    private readonly ImageView image;

    public IconButton(Context context) : base(context)
    {
        var size = Dimens.Dp(context, Dimens.IconButtonSize);
        LayoutParameters = new ViewGroup.LayoutParams(size, size);
        image = new ImageView(context);
        image.SetScaleType(ImageView.ScaleType.CenterInside);
        var iconSize = Dimens.Dp(context, Dimens.Space24);
        AddView(image, new FrameLayout.LayoutParams(iconSize, iconSize, GravityFlags.Center));
        SetBackdrop(false);
        Clickable = true;
        Focusable = true;
        ContentDescription = "图标按钮";
        ControlHelpers.AddPressFeedback(this);
    }

    public void SetIconSize(float sizeDp)
    {
        var size = Dimens.Dp(Context!, sizeDp);
        image.LayoutParameters = new FrameLayout.LayoutParams(size, size, GravityFlags.Center);
    }

    public void SetIcon(int resourceId, string accessibleName)
    {
        image.SetImageResource(resourceId);
        image.SetColorFilter(Palette.Text);
        ContentDescription = accessibleName;
    }

    public void SetIconColor(Color color) => image.SetColorFilter(color);

    public void SetSelected(bool selected)
    {
        image.SetColorFilter(selected ? Palette.Accent : Palette.Text);

    }
    public void SetBackdrop(bool enabled)
    {
        var states = new StateListDrawable();
        states.AddState([global::Android.Resource.Attribute.StatePressed],
            ControlHelpers.Shape(Context!, Palette.FillSecondary, Dimens.PillRadius));
        states.AddState([], ControlHelpers.Shape(Context!, enabled ? Palette.DetailBackButton : Color.Transparent, Dimens.PillRadius));
        Background = states;
    }

}

public sealed class SegmentedControl : LinearLayout
{
    private readonly List<TextView> options = [];
    private int selectedIndex;

    public SegmentedControl(Context context) : base(context)
    {
        Orientation = Orientation.Horizontal;
        SetPadding(Dimens.Dp(context, Dimens.Space3), Dimens.Dp(context, Dimens.Space3),
            Dimens.Dp(context, Dimens.Space3), Dimens.Dp(context, Dimens.Space3));
        Background = ControlHelpers.Shape(context, Palette.Fill, Dimens.PillRadius);
        ContentDescription = "分段选择";
    }

    public event EventHandler<int>? SelectionChanged;

    public int SelectedIndex => selectedIndex;

    public void SetOptions(IReadOnlyList<string> labels, int initialIndex = 0, bool fillWidth = false)
    {
        RemoveAllViews();
        options.Clear();
        selectedIndex = labels.Count == 0 ? 0 : Math.Clamp(initialIndex, 0, labels.Count - 1);
        for (var index = 0; index < labels.Count; index++)
        {
            var optionIndex = index;
            var option = ControlHelpers.Text(Context!, labels[index], TextRole.ButtonSmall);
            option.Gravity = GravityFlags.Center;
            option.ContentDescription = labels[index];
            option.Clickable = true;
            option.Focusable = true;
            option.SetPadding(Dimens.Dp(Context!, Dimens.Space14), Dimens.Dp(Context!, Dimens.Space8),
                Dimens.Dp(Context!, Dimens.Space14), Dimens.Dp(Context!, Dimens.Space8));
            option.Click += (_, _) => Select(optionIndex);
            ControlHelpers.AddPressFeedback(option);
            options.Add(option);
            var height = Dimens.Dp(Context!, Dimens.SegmentedHeight);
            AddView(option, fillWidth
                ? new LinearLayout.LayoutParams(0, height, 1f)
                : new LinearLayout.LayoutParams(LayoutParams.WrapContent, height));
        }

        UpdateSelection();
    }

    public void Select(int index)
    {
        if (index < 0 || index >= options.Count || selectedIndex == index)
            return;
        selectedIndex = index;
        UpdateSelection();
        SelectionChanged?.Invoke(this, index);
    }

    public void SetSelectedIndex(int index)
    {
        if (index < 0 || index >= options.Count || selectedIndex == index)
            return;
        selectedIndex = index;
        UpdateSelection();
    }

    public void SetEnabledState(bool enabled)
    {
        Enabled = enabled;
        Alpha = enabled ? 1f : 0.45f;
        foreach (var option in options)
        {
            option.Enabled = enabled;
            option.Clickable = enabled;
        }
    }

    private void UpdateSelection()
    {
        for (var index = 0; index < options.Count; index++)
        {
            var selected = index == selectedIndex;
            options[index].SetBackground(ControlHelpers.Shape(Context!, selected ? Palette.FillSelected : Color.Transparent,
                Dimens.PillRadius));
            options[index].SetTextColor(selected ? Palette.White : Palette.SecondaryText);
        }
    }
}

public class Chip : TextView
{
    public Chip(Context context) : base(context)
    {
        Gravity = GravityFlags.Center;
        TextStyles.Apply(this, TextRole.Caption);
        SetPadding(Dimens.Dp(context, Dimens.Space8), Dimens.Dp(context, Dimens.Space4),
            Dimens.Dp(context, Dimens.Space8), Dimens.Dp(context, Dimens.Space4));
        Background = ControlHelpers.Shape(context, Palette.FillSecondary, Dimens.PillRadius);
    }
}

public sealed class CountPill : Chip
{
    public CountPill(Context context) : base(context)
    {
        TextStyles.Apply(this, TextRole.Count);
        var horizontal = Dimens.Dp(context, Dimens.Space10);
        SetPadding(horizontal, 0, horizontal, 0);
        SetHeight(Dimens.Dp(context, Dimens.CountHeight));
        ContentDescription = "数量";
    }
}

public sealed class Toggle : LinearLayout
{
    private readonly View track;
    private readonly View thumb;
    private bool isChecked;

    public Toggle(Context context) : base(context)
    {
        Orientation = Orientation.Horizontal;
        SetGravity(GravityFlags.CenterVertical);
        var trackWidth = Dimens.Dp(context, Dimens.ToggleTrackWidth);
        var trackHeight = Dimens.Dp(context, Dimens.ToggleTrackHeight);
        track = new View(context);
        thumb = new View(context);
        var switchView = new FrameLayout(context) { ContentDescription = "开关" };
        switchView.AddView(track, new FrameLayout.LayoutParams(trackWidth, trackHeight, GravityFlags.Center));
        var thumbSize = Dimens.Dp(context, Dimens.ToggleThumbSize);
        switchView.AddView(thumb, new FrameLayout.LayoutParams(thumbSize, thumbSize, GravityFlags.CenterVertical | GravityFlags.Left)
        {
            LeftMargin = Dimens.Dp(context, Dimens.ToggleThumbInset)
        });
        var rowHeight = Dimens.Dp(context, Dimens.SkeletonMinimumHeight);
        AddView(switchView, new LinearLayout.LayoutParams(trackWidth + Dimens.Dp(context, Dimens.Space6), rowHeight));
        Clickable = true;
        Focusable = true;
        Click += (_, _) => SetChecked(!isChecked);
        ContentDescription = "开关";
        ControlHelpers.AddPressFeedback(this);
        SetChecked(false);
    }

    public event EventHandler<bool>? CheckedChanged;

    public bool IsChecked => isChecked;

    public void SetChecked(bool value)
    {
        if (isChecked == value)
        {
            UpdateColors();
            return;
        }

        isChecked = value;
        UpdateColors();
        CheckedChanged?.Invoke(this, value);
    }

    private void UpdateColors()
    {
        track.SetBackground(ControlHelpers.Shape(Context!, isChecked ? Palette.Accent : Palette.FillSelected, Dimens.PillRadius));
        thumb.SetBackground(ControlHelpers.Shape(Context!, Palette.Text, Dimens.PillRadius));
        thumb.TranslationX = isChecked ? Dimens.Dp(Context!, Dimens.ToggleThumbShift) : 0;
        ContentDescription = isChecked ? "已开启" : "已关闭";
    }
}

public sealed class ListRow : LinearLayout
{
    private readonly ImageView icon;
    private readonly TextView title;
    private readonly TextView description;
    private readonly FrameLayout trailing;

    public ListRow(Context context) : base(context)
    {
        Orientation = Orientation.Horizontal;
        SetGravity(GravityFlags.CenterVertical);
        SetPadding(Dimens.Dp(context, Dimens.Space14), Dimens.Dp(context, Dimens.Space10),
            Dimens.Dp(context, Dimens.Space14), Dimens.Dp(context, Dimens.Space10));
        Background = ControlHelpers.Shape(context, Palette.Fill, Dimens.ListRadius);

        icon = new ImageView(context) { Visibility = ViewStates.Gone };
        icon.SetScaleType(ImageView.ScaleType.CenterInside);
        var iconSize = Dimens.Dp(context, Dimens.Space24);
        AddView(icon, new LinearLayout.LayoutParams(iconSize, iconSize) { RightMargin = Dimens.Dp(context, Dimens.Space12) });

        var textColumn = new LinearLayout(context) { Orientation = Orientation.Vertical };
        title = ControlHelpers.Text(context, string.Empty, TextRole.BodyStrong);
        description = ControlHelpers.Text(context, string.Empty, TextRole.Caption);
        textColumn.AddView(title, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
        textColumn.AddView(description, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
        AddView(textColumn, new LinearLayout.LayoutParams(0, LayoutParams.WrapContent, 1f));
        trailing = new FrameLayout(context);
        AddView(trailing, new LinearLayout.LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
        {
            LeftMargin = Dimens.Dp(context, Dimens.Space12)
        });
        SetMinimumHeight(Dimens.Dp(context, Dimens.SkeletonMinimumHeight));
    }

    public void SetContent(string titleText, string? descriptionText = null)
    {
        title.Text = titleText;
        description.Text = descriptionText;
        description.Visibility = string.IsNullOrEmpty(descriptionText) ? ViewStates.Gone : ViewStates.Visible;
        ContentDescription = string.IsNullOrEmpty(descriptionText) ? titleText : $"{titleText}，{descriptionText}";
    }

    public void SetLeadingIcon(int resourceId, string accessibleName)
    {
        icon.SetImageResource(resourceId);
        icon.SetColorFilter(Palette.SecondaryText);
        icon.ContentDescription = accessibleName;
        icon.Visibility = ViewStates.Visible;
    }

    public void SetTrailing(View? view)
    {
        trailing.RemoveAllViews();
        if (view is not null)
            trailing.AddView(view);
    }
}

public sealed class TextField : LinearLayout
{
    private readonly EditText input;
    private readonly TextView error;
    private string? errorMessage;

    public string FieldName { get; set; } = "输入框";

    public TextField(Context context) : base(context)
    {
        Orientation = Orientation.Vertical;
        input = new EditText(context);
        input.SetSingleLine(true);
        TextStyles.Apply(input, TextRole.Input);
        var inset = Dimens.Dp(context, Dimens.Space14);
        input.SetPadding(inset, 0, inset, 0);
        input.SetHintTextColor(Palette.FaintText);
        input.Background = ControlHelpers.Shape(context, Palette.Fill, Dimens.InputRadius);
        input.FocusChange += (_, _) => ApplyBorder();
        input.ContentDescription = "输入框";
        AddView(input, new LinearLayout.LayoutParams(LayoutParams.MatchParent, Dimens.Dp(context, Dimens.InputHeight)));
        error = ControlHelpers.Text(context, string.Empty, TextRole.Error);
        error.Visibility = ViewStates.Gone;
        error.SetPadding(Dimens.Dp(context, Dimens.Space4), Dimens.Dp(context, Dimens.Space4),
            Dimens.Dp(context, Dimens.Space4), Dimens.Dp(context, Dimens.Space4));
        AddView(error, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
    }

    public EditText Input => input;

    public void SetError(string? message)
    {
        errorMessage = message;
        error.Text = message;
        error.Visibility = string.IsNullOrEmpty(message) ? ViewStates.Gone : ViewStates.Visible;
        input.ContentDescription = string.IsNullOrEmpty(message) ? FieldName : $"{FieldName}，{message}";
        ApplyBorder();
    }

    private void ApplyBorder()
    {
        var background = ControlHelpers.Shape(Context!, Palette.Fill, Dimens.InputRadius);
        if (!string.IsNullOrEmpty(errorMessage) || input.HasFocus)
            background.SetStroke(Dimens.Dp(Context!, Dimens.SelectedStroke), !string.IsNullOrEmpty(errorMessage) ? Palette.Danger : Palette.Accent);
        input.Background = background;
    }
}
