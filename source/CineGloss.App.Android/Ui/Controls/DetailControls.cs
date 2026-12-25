using System.Globalization;
using Android.Content;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Ui.Theme;
using CineGloss.Presentation.Library;
using Orientation = Android.Widget.Orientation;

namespace CineGloss.App.Android.Ui.Controls;

/// <summary>Round photo, name and character of one cast member.</summary>
public sealed class CastCard : LinearLayout
{
    private readonly ImageView photo;
    private readonly TextView initial;

    public CastCard(Context context, CastItem cast) : base(context)
    {
        Orientation = Orientation.Vertical;
        SetGravity(GravityFlags.CenterHorizontal);
        var size = Dimens.Dp(context, Dimens.CastAvatarSize);
        var avatar = new FrameLayout(context)
        {
            Background = ControlHelpers.Shape(context, Palette.FillSecondary, Dimens.PillRadius),
            ClipToOutline = true
        };
        // The first text element keeps combining marks and surrogate pairs together.
        initial = ControlHelpers.Text(context, StringInfo.GetNextTextElement(cast.Name), TextRole.Body);
        TextStyles.ApplyFont(initial, 22, 600);
        initial.SetTextColor(Palette.SecondaryText);
        initial.Gravity = GravityFlags.Center;
        avatar.AddView(initial, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        photo = new ImageView(context);
        photo.SetScaleType(ImageView.ScaleType.CenterCrop);
        avatar.AddView(photo, new FrameLayout.LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
        AddView(avatar, new LayoutParams(size, size) { BottomMargin = Dimens.Dp(context, Dimens.Space6) });

        AddCentered(context, cast.Name, TextRole.Caption, Palette.Text);
        if (!string.IsNullOrWhiteSpace(cast.Character))
            AddCentered(context, cast.Character, TextRole.FaintCaption, Palette.FaintText);
        ContentDescription = string.Join("，", new[] { cast.Name, cast.Character }.Where(text => !string.IsNullOrWhiteSpace(text)));
    }

    public void SetPhoto(Drawable? image)
    {
        photo.SetImageDrawable(image);
        initial.Visibility = image is null ? ViewStates.Visible : ViewStates.Invisible;
    }

    private void AddCentered(Context context, string value, TextRole role, global::Android.Graphics.Color color)
    {
        var text = ControlHelpers.Text(context, value, role);
        text.SetTextColor(color);
        text.Gravity = GravityFlags.CenterHorizontal;
        AddView(text, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));
    }
}

/// <summary>Labelled facts in equal columns.</summary>
public sealed class FactGrid : LinearLayout
{
    public FactGrid(Context context, IReadOnlyList<FactItem> facts, int columns) : base(context)
    {
        Orientation = Orientation.Vertical;
        var gap = Dimens.Dp(context, Dimens.Space16);
        foreach (var items in facts.Chunk(columns))
        {
            var row = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            for (var column = 0; column < columns; column++)
            {
                var cell = new LinearLayout(context) { Orientation = Orientation.Vertical };
                if (column < items.Length)
                {
                    var label = ControlHelpers.Text(context, items[column].Label, TextRole.FaintCaption);
                    TextStyles.ApplyFont(label, 11, 400);
                    cell.AddView(label);
                    var value = ControlHelpers.Text(context, items[column].Value, TextRole.Body);
                    TextStyles.ApplyFont(value, 13, 400);
                    cell.AddView(value);
                }
                row.AddView(cell, new LayoutParams(0, LayoutParams.WrapContent, 1f) { LeftMargin = column == 0 ? 0 : gap });
            }
            AddView(row, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent)
            {
                TopMargin = ChildCount == 0 ? 0 : Dimens.Dp(context, Dimens.Space12)
            });
        }
    }
}

/// <summary>One of the video, audio and subtitle boxes of the playing file.</summary>
public sealed class FileCell : LinearLayout
{
    public FileCell(Context context, FactItem cell) : base(context)
    {
        Orientation = Orientation.Vertical;
        Background = ControlHelpers.Shape(context, Palette.Fill, Dimens.ListRadius);
        var side = Dimens.Dp(context, Dimens.Space14);
        var edge = Dimens.Dp(context, Dimens.Space12);
        SetPadding(side, edge, side, edge);
        var label = ControlHelpers.Text(context, cell.Label, TextRole.BodyStrong);
        TextStyles.ApplyFont(label, 13, 700);
        AddView(label, new LayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent)
        {
            BottomMargin = Dimens.Dp(context, Dimens.Space4)
        });
        var value = ControlHelpers.Text(context, cell.Value, TextRole.Body);
        TextStyles.ApplyFont(value, 13, 400);
        value.SetTextColor(Palette.SecondaryText);
        AddView(value);
        ContentDescription = $"{cell.Label}，{cell.Value}";
    }
}
