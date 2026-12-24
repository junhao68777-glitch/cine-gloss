using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Text;
using Android.Views;
using Android.Views.InputMethods;
using Android.Widget;
using CineGloss.App.Android.Ui.Theme;

namespace CineGloss.App.Android.Ui.Controls;

public enum InputKind
{
    Text,
    Url,
    Number,
    Secret
}

public sealed class InputDialog(Context context)
{
    private global::Android.App.Dialog? window;

    public bool IsShowing => window?.IsShowing == true;

    public void Dismiss()
    {
        window?.Dismiss();
        window = null;
    }

    public void Show(
        string title,
        string value,
        string hint,
        InputKind kind,
        Action<string> save,
        Action? clear = null,
        string? note = null,
        Func<string, string?>? validate = null)
    {
        Dismiss();

        var scrim = new FrameLayout(context);
        scrim.SetBackgroundColor(Palette.DialogScrim);
        scrim.Clickable = true;
        scrim.Click += (_, _) => Dismiss();

        var card = new LinearLayout(context) { Orientation = Orientation.Vertical, Clickable = true };
        card.SetPadding(Dimens.Dp(context, Dimens.Space20), Dimens.Dp(context, Dimens.Space20),
            Dimens.Dp(context, Dimens.Space20), Dimens.Dp(context, Dimens.Space16));
        card.Background = ControlHelpers.Shape(context, Palette.Frosted, Dimens.LargeRadius);
        card.Elevation = Dimens.Dp(context, Dimens.Space12);

        card.AddView(ControlHelpers.Text(context, title, TextRole.DialogTitle));

        var field = new TextField(context) { FieldName = title };
        var input = field.Input;
        input.Hint = hint;
        input.ImeOptions = ImeAction.Done;
        switch (kind)
        {
            case InputKind.Url:
                input.InputType = InputTypes.ClassText | InputTypes.TextVariationUri | InputTypes.TextFlagNoSuggestions;
                input.Text = value;
                break;
            case InputKind.Number:
                input.InputType = InputTypes.ClassNumber;
                input.Text = value;
                break;
            case InputKind.Secret:
                input.InputType = InputTypes.ClassText | InputTypes.TextVariationPassword | InputTypes.TextFlagNoSuggestions;
                input.ImportantForAutofill = ImportantForAutofill.No;
                input.Text = string.Empty;
                break;
            default:
                input.InputType = InputTypes.ClassText;
                input.Text = value;
                break;
        }
        if (input.Text is { Length: > 0 } existing)
            input.SetSelection(existing.Length);

        card.AddView(field, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, Dimens.Space14)
        });

        if (!string.IsNullOrEmpty(note))
        {
            var noteView = ControlHelpers.Text(context, note, TextRole.FaintCaption);
            noteView.SetTextColor(Palette.SecondaryText);
            card.AddView(noteView, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            {
                TopMargin = Dimens.Dp(context, Dimens.Space8)
            });
        }

        var actions = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        actions.SetGravity(GravityFlags.CenterVertical);

        if (clear is not null)
        {
            var clearBtn = new PillButton(context) { Label = "清除", Tone = ButtonTone.Danger, Compact = true };
            clearBtn.Click += (_, _) =>
            {
                clear();
                Dismiss();
            };
            actions.AddView(clearBtn);
        }

        actions.AddView(new View(context), new LinearLayout.LayoutParams(0, 0, 1f));

        var cancelBtn = new PillButton(context) { Label = "取消", Tone = ButtonTone.Secondary, Compact = true };
        cancelBtn.Click += (_, _) => Dismiss();
        actions.AddView(cancelBtn);

        void TrySave()
        {
            var text = input.Text ?? string.Empty;
            if (validate is not null && validate(text) is { Length: > 0 } error)
            {
                field.SetError(error);
                return;
            }
            field.SetError(null);
            save(text);
            Dismiss();
        }

        var saveBtn = new PillButton(context) { Label = "保存", Tone = ButtonTone.Primary, Compact = true };
        saveBtn.Click += (_, _) => TrySave();
        actions.AddView(saveBtn, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
        {
            LeftMargin = Dimens.Dp(context, Dimens.Space8)
        });

        input.EditorAction += (_, args) =>
        {
            if (args.ActionId == ImeAction.Done)
            {
                TrySave();
                args.Handled = true;
            }
        };

        card.AddView(actions, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dimens.Dp(context, Dimens.Space18)
        });

        var maxWidth = Math.Min(
            Dimens.Dp(context, Dimens.DialogWidth),
            (context.Resources?.DisplayMetrics?.WidthPixels ?? int.MaxValue) - Dimens.Dp(context, Dimens.Space32));
        scrim.AddView(card, new FrameLayout.LayoutParams(maxWidth, ViewGroup.LayoutParams.WrapContent, GravityFlags.Center));

        var dialog = new global::Android.App.Dialog(context, global::Android.Resource.Style.ThemeTranslucentNoTitleBar);
        dialog.RequestWindowFeature((int)WindowFeatures.NoTitle);
        dialog.SetContentView(scrim);
        dialog.SetCancelable(true);
        dialog.SetCanceledOnTouchOutside(true);
        dialog.Window?.SetBackgroundDrawable(new ColorDrawable(Color.Transparent));
        dialog.Window?.SetLayout(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent);
        dialog.Window?.SetSoftInputMode(SoftInput.AdjustResize | SoftInput.StateVisible);
        dialog.DismissEvent += (_, _) =>
        {
            if (ReferenceEquals(window, dialog))
                window = null;
        };
        window = dialog;
        dialog.Show();

        input.Post(() =>
        {
            input.RequestFocus();
            if (context.GetSystemService(Context.InputMethodService) is InputMethodManager imm)
                imm.ShowSoftInput(input, ShowFlags.Implicit);
        });
    }
}
