using CineGloss.Core.Abstractions;
using CineGloss.Core.Input;

namespace CineGloss.Presentation.Player.Lookup;

public sealed record CursorTarget(WordRef Word, CursorBox Box);

public sealed class GamepadCursor(PlayerLookup lookup, ISettingsStore settings, Func<TimeSpan> clock)
{
    private IReadOnlyList<CursorTarget> targets = [];
    private IReadOnlyList<CursorBox> boxes = [];
    private CursorBox? primaryLine;
    private double width, height, x, y;
    private bool hasPosition;
    private int? pointedIndex;
    private WordRef? cardWord;
    private TimeSpan lastMovement;

    public bool IsVisible { get; private set; }
    public double X => x;
    public double Y => y;
    /// <summary>The word whose pointing area contains the cursor; the cursor is never pulled onto it.</summary>
    public WordRef? PointedWord => pointedIndex is { } index ? targets[index].Word : null;
    public event EventHandler? Changed;

    public void SetArea(double width, double height)
    {
        var previous = DisplayState();
        this.width = Math.Max(width, 0);
        this.height = Math.Max(height, 0);
        ClampPosition();
        NotifyIfChanged(previous);
    }

    public void SetTargets(IReadOnlyList<CursorTarget> targets, CursorBox? primaryLine)
    {
        var previous = DisplayState();
        var previousBox = pointedIndex is { } index ? boxes[index] : (CursorBox?)null;
        this.targets = targets;
        boxes = targets.Select(target => target.Box).ToArray();
        this.primaryLine = primaryLine;
        if (previous.Word is { } word && previousBox is { } oldBox)
        {
            for (var i = 0; i < targets.Count; i++)
            {
                if (targets[i].Word != word)
                    continue;
                x += boxes[i].CenterX - oldBox.CenterX;
                y += boxes[i].CenterY - oldBox.CenterY;
                ClampPosition();
                break;
            }
        }
        pointedIndex = IsVisible ? WordHitAreas.Find(x, y, boxes) : null;
        NotifyIfChanged(previous);
    }

    public void Update(double stickX, double stickY, TimeSpan elapsed)
    {
        if (!lookup.IsAvailable || width <= 0 || height <= 0)
            return;

        if (!VirtualCursor.IsActive(stickX, stickY))
        {
            if (IsVisible && lookup.Card is null && clock() - lastMovement >= VirtualCursor.HideAfter)
                Hide();
            return;
        }

        var previous = DisplayState();
        if (!IsVisible)
        {
            if (!hasPosition)
            {
                x = primaryLine?.CenterX ?? width / 2;
                y = primaryLine?.CenterY ?? height * .8;
                ClampPosition();
                hasPosition = true;
            }
            IsVisible = true;
        }
        else
        {
            (x, y) = VirtualCursor.Move(x, y, stickX, stickY,
                VirtualCursor.PixelsPerSecond(settings.Current.Gamepad.CursorSpeed), elapsed, width, height);
        }
        lastMovement = clock();
        pointedIndex = WordHitAreas.Find(x, y, boxes);
        NotifyIfChanged(previous);
    }

    public void JumpToFirstWord()
    {
        if (!lookup.IsAvailable || targets.Count == 0 || width <= 0 || height <= 0)
            return;

        var previous = DisplayState();
        (x, y) = (boxes[0].CenterX, boxes[0].CenterY);
        ClampPosition();
        hasPosition = IsVisible = true;
        lastMovement = clock();
        pointedIndex = WordHitAreas.Find(x, y, boxes) ?? 0;
        NotifyIfChanged(previous);
    }

    public void KeepVisible() => lastMovement = clock();

    public void Hide()
    {
        if (!IsVisible)
            return;

        var previous = DisplayState();
        IsVisible = false;
        pointedIndex = null;
        NotifyIfChanged(previous);
    }

    private void ClampPosition()
    {
        x = Math.Clamp(x, 0, width);
        y = Math.Clamp(y, 0, height);
    }

    private (bool Visible, double X, double Y, WordRef? Word) DisplayState() => (IsVisible, X, Y, PointedWord);

    private void NotifyIfChanged((bool Visible, double X, double Y, WordRef? Word) previous)
    {
        var current = DisplayState();
        if (previous.Word != current.Word)
        {
            var ownedWord = cardWord;
            cardWord = current.Word;
            if (current.Word is not { } next || !lookup.OpenAt(next))
            {
                cardWord = null;
                if (ownedWord is { } old && lookup.IsCardFor(old))
                    lookup.CloseCard();
                lookup.PointerAt(null);
            }
        }
        else if (!previous.Visible && current.Visible)
        {
            lookup.PointerAt(null);
        }

        if (previous != DisplayState())
            Changed?.Invoke(this, EventArgs.Empty);
    }
}
