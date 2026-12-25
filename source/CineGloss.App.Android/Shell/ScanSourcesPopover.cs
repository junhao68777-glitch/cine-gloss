using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Controls;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Shell;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Shell;

internal sealed class ScanSourcesPopover : AnchoredPopover
{
    private readonly LinearLayout list;

    public ScanSourcesPopover(Context context, Action onDismiss) : base(context, "正在同步", onDismiss)
    {
        list = new LinearLayout(context) { Orientation = Orientation.Vertical };
        Card.AddView(list, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
    }

    public void Show(IReadOnlyList<ScanSourceRow> rows, bool scanning)
    {
        Update(rows, scanning);
        Open();
    }

    public void Update(IReadOnlyList<ScanSourceRow> rows, bool scanning)
    {
        Heading.Text = scanning ? "正在同步" : "同步结果";
        list.RemoveAllViews();
        for (var index = 0; index < rows.Count; index++)
        {
            if (index > 0)
            {
                var divider = new View(Context!);
                divider.SetBackgroundColor(Palette.Divider);
                list.AddView(divider, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(Dimens.Hairline)));
            }
            list.AddView(CreateRow(rows[index]), new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        }
    }

    private View CreateRow(ScanSourceRow source)
    {
        var context = Context!;
        var row = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        row.SetGravity(GravityFlags.CenterVertical);
        row.SetPadding(0, Dp(10), 0, Dp(10));
        var icon = new ImageView(context);
        icon.SetImageResource(source.Icon == "server" ? Resource.Drawable.ic_server : Resource.Drawable.ic_folder);
        icon.SetColorFilter(Palette.Text);
        row.AddView(icon, new LinearLayout.LayoutParams(Dp(18), Dp(18)) { RightMargin = Dp(12) });

        var copy = new LinearLayout(context) { Orientation = Orientation.Vertical };
        var name = ControlHelpers.Text(context, source.Label, TextRole.BodyStrong);
        TextStyles.ApplyFont(name, 14, 400);
        name.SetTextColor(Palette.White);
        copy.AddView(name);
        var status = ControlHelpers.Text(context, source.Status, TextRole.FaintCaption);
        TextStyles.ApplyFont(status, 12, 400);
        status.SetTextColor(Palette.FaintText);
        copy.AddView(status);
        row.AddView(copy, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        return row;
    }
}
