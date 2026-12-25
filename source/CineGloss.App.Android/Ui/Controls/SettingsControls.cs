using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Theme;

namespace CineGloss.App.Android.Ui.Controls;

public sealed class OutlineChip : TextView
{
    public OutlineChip(Context context, string text) : base(context)
    {
        Text = text;
        Gravity = GravityFlags.Center;
        TextStyles.Apply(this, TextRole.Score);
        SetTextColor(Palette.SecondaryText);
        SetHeight(Dimens.Dp(context, Dimens.Space24));
        var pad = Dimens.Dp(context, Dimens.Space8);
        SetPadding(pad, 0, pad, 0);
        var background = ControlHelpers.Shape(context, Color.Transparent, Dimens.Space6);
        background.SetStroke(Dimens.Dp(context, Dimens.Hairline), Palette.FillSelected);
        Background = background;
    }
}

/// <summary>The texts of a settings row, for rows whose content changes while they are shown.</summary>
public sealed class SettingsRow(TextView title, TextView description)
{
    public void SetText(string titleText, string? descriptionText, Color descriptionColor)
    {
        title.Text = titleText;
        description.Text = descriptionText ?? string.Empty;
        description.SetTextColor(descriptionColor);
        description.Visibility = string.IsNullOrEmpty(descriptionText) ? ViewStates.Gone : ViewStates.Visible;
    }
}

public sealed class SettingsGroup : LinearLayout
{
    public SettingsGroup(Context context, float radius = Dimens.ListRadius) : base(context)
    {
        Orientation = Orientation.Vertical;
        Background = ControlHelpers.Shape(context, Palette.Fill, radius);
        ClipToOutline = true;
    }

    public SettingsRow AddRow(string title, string? description, View? trailing, Action? click)
    {
        var context = Context!;
        var row = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        row.SetGravity(GravityFlags.CenterVertical);
        var horizontal = Dimens.Dp(context, Dimens.Space16);
        var vertical = Dimens.Dp(context, Dimens.Space10);
        row.SetPadding(horizontal, vertical, horizontal, vertical);
        row.SetMinimumHeight(Dimens.Dp(context, Dimens.SettingsRowHeight));
        var text = new LinearLayout(context) { Orientation = Orientation.Vertical };
        var titleView = ControlHelpers.Text(context, title, TextRole.SettingsGroupTitle);
        text.AddView(titleView);
        var descriptionView = ControlHelpers.Text(context, description ?? string.Empty, TextRole.FaintCaption);
        if (string.IsNullOrEmpty(description))
            descriptionView.Visibility = ViewStates.Gone;
        text.AddView(descriptionView, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, Dimens.Space2)
        });
        row.AddView(text, new LayoutParams(0, LayoutParams.WrapContent, 1f));
        if (trailing is not null)
            row.AddView(trailing, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
            {
                LeftMargin = horizontal
            });
        if (click is not null)
        {
            row.Clickable = true;
            row.Focusable = true;
            row.Click += (_, _) => click();
            ControlHelpers.AddPressFeedback(row);
        }
        AddRowView(row);
        return new SettingsRow(titleView, descriptionView);
    }

    public void AddChoiceRow(string title, string? description, IReadOnlyList<string> options, int selected, Action<int> changed)
    {
        var context = Context!;
        var current = options.Count == 0 ? 0 : Math.Clamp(selected, 0, options.Count - 1);
        var button = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        button.SetGravity(GravityFlags.CenterVertical);
        var label = ControlHelpers.Text(context, options.Count > 0 ? options[current] : string.Empty, TextRole.ButtonSmall);
        label.SetTextColor(Palette.SecondaryText);
        var arrow = new ImageView(context) { ImportantForAccessibility = ImportantForAccessibility.No };
        arrow.SetImageResource(Resource.Drawable.ic_down);
        arrow.SetColorFilter(Palette.SecondaryText);
        button.AddView(label);
        button.AddView(arrow, new LayoutParams(Dimens.Dp(context, 16), Dimens.Dp(context, 16))
        {
            LeftMargin = Dimens.Dp(context, Dimens.Space6)
        });

        void OpenMenu()
        {
            if (options.Count == 0)
                return;
            var menu = new PopupMenu(context);
            menu.SetItems(options, current);
            var scroll = new ScrollView(context) { FillViewport = true, VerticalScrollBarEnabled = false };
            scroll.AddView(menu);
            var width = Dimens.Dp(context, 210);
            var height = Dimens.Dp(context, 12 + 48 * options.Count);
            var popup = new PopupWindow(scroll, width, height, true)
            {
                OutsideTouchable = true,
                Elevation = Dimens.Dp(context, Dimens.Space12)
            };
            popup.SetBackgroundDrawable(new ColorDrawable(Color.Transparent));
            menu.ItemSelected += (_, index) =>
            {
                current = index;
                label.Text = options[index];
                changed(index);
                popup.Dismiss();
            };
            var pos = new int[2];
            button.GetLocationInWindow(pos);
            var displayHeight = context.Resources?.DisplayMetrics?.HeightPixels ?? int.MaxValue;
            var x = pos[0] + button.Width - width;
            var y = pos[1] + button.Height + Dimens.Dp(context, 4);
            if (y + height > displayHeight - Dimens.Dp(context, 90))
                y = pos[1] - height - Dimens.Dp(context, 4);
            popup.ShowAtLocation(button, GravityFlags.Top | GravityFlags.Left, Math.Max(0, x), Math.Max(0, y));
        }

        AddRow(title, description, button, OpenMenu);
    }

    public void AddToggleRow(string title, string? description, bool value, Action<bool> changed)
    {
        var toggle = new Toggle(Context!);
        toggle.SetChecked(value);
        toggle.CheckedChanged += (_, next) => changed(next);
        AddRow(title, description, toggle, () => toggle.SetChecked(!toggle.IsChecked));
    }

    public void AddValueArrowRow(string title, string? description, string value, Action click, Color? dotColor = null)
    {
        var context = Context!;
        var trailing = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        trailing.SetGravity(GravityFlags.CenterVertical);
        if (dotColor is { } color)
        {
            var dot = new View(context) { Background = ControlHelpers.Shape(context, color, Dimens.PillRadius) };
            trailing.AddView(dot, new LayoutParams(Dimens.Dp(context, 7), Dimens.Dp(context, 7))
            {
                RightMargin = Dimens.Dp(context, Dimens.Space6)
            });
        }
        var label = ControlHelpers.Text(context, value, TextRole.ButtonSmall);
        label.SetTextColor(dotColor.HasValue ? Palette.Text : Palette.SecondaryText);
        label.SetSingleLine();
        trailing.AddView(label);
        var arrow = new ImageView(context) { ImportantForAccessibility = ImportantForAccessibility.No };
        arrow.SetImageResource(Resource.Drawable.ic_chev);
        arrow.SetColorFilter(Palette.SecondaryText);
        trailing.AddView(arrow, new LayoutParams(Dimens.Dp(context, 16), Dimens.Dp(context, 16))
        {
            LeftMargin = Dimens.Dp(context, Dimens.Space6)
        });
        AddRow(title, description, trailing, click);
    }

    public static TextView CreateSectionHeader(Context context, string title)
    {
        var view = ControlHelpers.Text(context, title, TextRole.FaintCaption);
        view.SetPadding(Dimens.Dp(context, Dimens.Space4), Dimens.Dp(context, Dimens.Space18),
            0, Dimens.Dp(context, Dimens.Space6));
        return view;
    }

    public void AddRowView(View row)
    {
        if (ChildCount > 0)
            AddView(new View(Context) { Background = new global::Android.Graphics.Drawables.ColorDrawable(Palette.Divider) },
                new LayoutParams(LayoutParams.MatchParent, Dimens.Dp(Context!, Dimens.Hairline)));
        AddView(row, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
    }
}
