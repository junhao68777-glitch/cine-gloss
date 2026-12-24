using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Views.InputMethods;
using Android.Widget;
using CineGloss.App.Android.Ui.Theme;

namespace CineGloss.App.Android.Ui.Controls;

public static class ModelMenu
{
    public static PopupWindow Show(View anchor, IReadOnlyList<string> models, string current, string? note, Action<string> pick)
    {
        var context = anchor.Context!;
        var panel = new LinearLayout(context) { Orientation = Orientation.Vertical };
        panel.SetPadding(Dimens.Dp(context, Dimens.Space6), Dimens.Dp(context, Dimens.Space6),
            Dimens.Dp(context, Dimens.Space6), Dimens.Dp(context, Dimens.Space8));
        panel.Background = ControlHelpers.Shape(context, Palette.MenuBackground, Dimens.ListRadius);
        panel.Elevation = Dimens.Dp(context, Dimens.Space12);

        PopupWindow? popup = null;

        if (!string.IsNullOrEmpty(note))
        {
            var noteText = ControlHelpers.Text(context, note, TextRole.FaintCaption);
            noteText.SetPadding(Dimens.Dp(context, Dimens.Space12), Dimens.Dp(context, Dimens.Space6),
                Dimens.Dp(context, Dimens.Space12), Dimens.Dp(context, Dimens.Space4));
            panel.AddView(noteText);
        }

        var list = new LinearLayout(context) { Orientation = Orientation.Vertical };
        var selected = -1;
        for (var i = 0; i < models.Count; i++)
        {
            if (string.Equals(models[i], current, StringComparison.Ordinal))
                selected = i;
        }
        var menu = new PopupMenu(context) { Background = new ColorDrawable(Color.Transparent), Elevation = 0 };
        menu.SetPadding(0, 0, 0, 0);
        menu.SetItems(models, selected >= 0 ? selected : 0);
        menu.ItemSelected += (_, index) =>
        {
            if (index >= 0 && index < models.Count)
            {
                pick(models[index]);
                popup?.Dismiss();
            }
        };
        list.AddView(menu);

        var maxListHeight = Dimens.Dp(context, 240);
        var listHeight = Math.Min(maxListHeight, Math.Max(Dimens.Dp(context, 48), Dimens.Dp(context, 48) * models.Count));
        var scroll = new ScrollView(context) { VerticalScrollBarEnabled = false };
        scroll.AddView(list);
        panel.AddView(scroll, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, listHeight));

        panel.AddView(new View(context) { Background = new ColorDrawable(Palette.Divider) },
            new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dimens.Dp(context, Dimens.Hairline))
            {
                TopMargin = Dimens.Dp(context, Dimens.Space4),
                BottomMargin = Dimens.Dp(context, Dimens.Space8)
            });

        var inputRow = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        inputRow.SetGravity(GravityFlags.CenterVertical);
        inputRow.SetPadding(Dimens.Dp(context, Dimens.Space6), 0, Dimens.Dp(context, Dimens.Space6), 0);

        var input = new EditText(context) { Hint = "输入模型名", Text = string.Empty };
        input.SetSingleLine(true);
        input.ImeOptions = ImeAction.Done;
        TextStyles.Apply(input, TextRole.ButtonSmall);
        input.SetHintTextColor(Palette.FaintText);
        var pad = Dimens.Dp(context, Dimens.Space10);
        input.SetPadding(pad, 0, pad, 0);
        input.Background = ControlHelpers.Shape(context, Palette.Fill, Dimens.Space8);

        void Commit()
        {
            var text = (input.Text ?? string.Empty).Trim();
            if (text.Length == 0)
                return;
            pick(text);
            popup?.Dismiss();
        }

        input.EditorAction += (_, args) =>
        {
            if (args.ActionId == ImeAction.Done)
            {
                Commit();
                args.Handled = true;
            }
        };

        var useBtn = new PillButton(context) { Label = "使用", Tone = ButtonTone.Primary, Compact = true };
        useBtn.Click += (_, _) => Commit();

        inputRow.AddView(input, new LinearLayout.LayoutParams(0, Dimens.Dp(context, 38), 1f));
        inputRow.AddView(useBtn, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
        {
            LeftMargin = Dimens.Dp(context, Dimens.Space8)
        });
        panel.AddView(inputRow);

        var width = Math.Max(anchor.Width, Dimens.Dp(context, 280));
        var displayWidth = context.Resources?.DisplayMetrics?.WidthPixels ?? int.MaxValue;
        width = Math.Min(width, displayWidth - Dimens.Dp(context, Dimens.Space24));

        popup = new PopupWindow(panel, width, ViewGroup.LayoutParams.WrapContent, true)
        {
            OutsideTouchable = true,
            Elevation = Dimens.Dp(context, Dimens.Space12),
            InputMethodMode = global::Android.Widget.InputMethod.Needed,
            SoftInputMode = SoftInput.AdjustResize
        };
        popup.SetBackgroundDrawable(new ColorDrawable(Color.Transparent));

        var pos = new int[2];
        anchor.GetLocationInWindow(pos);
        var x = Math.Clamp(pos[0] + anchor.Width - width, Dimens.Dp(context, Dimens.Space12),
            Math.Max(Dimens.Dp(context, Dimens.Space12), displayWidth - width - Dimens.Dp(context, Dimens.Space12)));
        var y = pos[1] + anchor.Height + Dimens.Dp(context, Dimens.Space4);
        popup.ShowAtLocation(anchor, GravityFlags.Top | GravityFlags.Left, x, y);
        return popup;
    }
}
