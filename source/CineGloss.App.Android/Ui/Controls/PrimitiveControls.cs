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
}

public sealed class PillButton : FrameLayout
{
    private readonly TextView label;
    private readonly ProgressBar progress;
    private ButtonTone tone = ButtonTone.Primary;
    private bool enabledByCaller = true;
    private string labelText = string.Empty;

    public PillButton(Context context) : base(context)
    {
        label = ControlHelpers.Text(context, string.Empty, TextRole.Button);
        label.Gravity = GravityFlags.Center;
        AddView(label, new FrameLayout.LayoutParams(LayoutParams.MatchParent, Dimens.Dp(context, Dimens.ButtonHeight)));

        progress = new ProgressBar(context) { Indeterminate = true, Visibility = ViewStates.Gone };
        var progressSize = Dimens.Dp(context, Dimens.Space20);
        AddView(progress, new FrameLayout.LayoutParams(progressSize, progressSize, GravityFlags.CenterVertical | GravityFlags.Left)
        {
            LeftMargin = Dimens.Dp(context, Dimens.Space16)
        });

        SetMinimumHeight(Dimens.Dp(context, Dimens.ButtonHeight));
        SetPadding(Dimens.Dp(context, Dimens.Space20), Dimens.Dp(context, Dimens.Space4),
            Dimens.Dp(context, Dimens.Space20), Dimens.Dp(context, Dimens.Space4));
        Clickable = true;
        Focusable = true;
        ContentDescription = "按钮";
        ControlHelpers.AddPressFeedback(this);
        ApplyTone();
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
            ApplyTone();
        }
    }

    public bool IsLoading { get; private set; }

    public void SetLoading(bool loading)
    {
        IsLoading = loading;
        progress.Visibility = loading ? ViewStates.Visible : ViewStates.Gone;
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
            ButtonTone.Text => Color.Transparent,
            ButtonTone.Accent => Palette.Accent,
            ButtonTone.Danger => Palette.DangerSurface,
            _ => Palette.FillSecondary,
        };
        var foreground = tone switch
        {
            ButtonTone.Primary => Palette.Background,
            ButtonTone.Accent => Palette.White,
            ButtonTone.Danger => Palette.DangerText,
            _ => Palette.Text,
        };
        Background = ControlHelpers.Shape(Context!, background, Dimens.PillRadius);
        label.SetTextColor(foreground);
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
        Background = ControlHelpers.Shape(context, Palette.Fill, Dimens.PillRadius);
        Clickable = true;
        Focusable = true;
        ContentDescription = "图标按钮";
        ControlHelpers.AddPressFeedback(this);
    }

    public void SetIcon(int resourceId, string accessibleName)
    {
        image.SetImageResource(resourceId);
        image.SetColorFilter(Palette.Text);
        ContentDescription = accessibleName;
    }

    public void SetSelected(bool selected)
    {
        image.SetColorFilter(selected ? Palette.Accent : Palette.Text);
        Background = ControlHelpers.Shape(Context!, selected ? Palette.AccentSoft : Palette.Fill, Dimens.PillRadius);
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

    public void SetOptions(IReadOnlyList<string> labels, int initialIndex = 0)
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
            AddView(option, new LinearLayout.LayoutParams(LayoutParams.WrapContent, Dimens.Dp(Context!, Dimens.SegmentedHeight), 1f));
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

    private void UpdateSelection()
    {
        for (var index = 0; index < options.Count; index++)
        {
            var selected = index == selectedIndex;
            options[index].SetBackground(ControlHelpers.Shape(Context!, selected ? Palette.FillSelected : Color.Transparent,
                Dimens.PillRadius));
            options[index].SetTextColor(selected ? Palette.Text : Palette.SecondaryText);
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
        SetTextColor(Palette.SecondaryText);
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

    public TextField(Context context) : base(context)
    {
        Orientation = Orientation.Vertical;
        input = new EditText(context);
        input.SetSingleLine(true);
        TextStyles.Apply(input, TextRole.Body);
        input.SetPadding(Dimens.Dp(context, Dimens.Space12), Dimens.Dp(context, Dimens.Space8),
            Dimens.Dp(context, Dimens.Space12), Dimens.Dp(context, Dimens.Space8));
        input.SetHintTextColor(Palette.FaintText);
        input.Background = ControlHelpers.Shape(context, Palette.Fill, Dimens.InputRadius);
        input.SetMinimumHeight(Dimens.Dp(context, Dimens.IconButtonSize));
        input.ContentDescription = "输入框";
        AddView(input, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
        error = ControlHelpers.Text(context, string.Empty, TextRole.Error);
        error.Visibility = ViewStates.Gone;
        error.SetPadding(Dimens.Dp(context, Dimens.Space4), Dimens.Dp(context, Dimens.Space4),
            Dimens.Dp(context, Dimens.Space4), Dimens.Dp(context, Dimens.Space4));
        AddView(error, new LinearLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
    }

    public EditText Input => input;

    public void SetError(string? message)
    {
        error.Text = message;
        error.Visibility = string.IsNullOrEmpty(message) ? ViewStates.Gone : ViewStates.Visible;
        var background = ControlHelpers.Shape(Context!, Palette.Fill, Dimens.InputRadius);
        if (!string.IsNullOrEmpty(message))
            background.SetStroke(Dimens.Dp(Context!, Dimens.Hairline), Palette.Danger);
        input.Background = background;
        input.ContentDescription = string.IsNullOrEmpty(message) ? input.Hint : $"{input.Hint}，{message}";
    }
}
