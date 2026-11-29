using System.Collections.Frozen;

namespace CineGloss.Core.Input;

public sealed record GamepadBinding(InputCommand Command, bool Repeats = false, bool Hold = false);

public static class GamepadBindings
{
    public static IReadOnlyDictionary<(InputContext Context, GamepadControl Control), GamepadBinding> Default { get; } = BuildDefault();

    public static InputCommand? Resolve(InputContext context, GamepadEvent gamepadEvent)
    {
        if (!Default.TryGetValue((context, gamepadEvent.Control), out var binding))
            return null;

        return gamepadEvent.Edge switch
        {
            GamepadEdge.Pressed => binding.Command,
            GamepadEdge.Repeated => binding.Repeats ? binding.Command : null,
            GamepadEdge.Released => binding.Hold ? binding.Command with { Phase = InputPhase.Released } : null,
            _ => null
        };
    }

    private static FrozenDictionary<(InputContext, GamepadControl), GamepadBinding> BuildDefault()
    {
        var map = new Dictionary<(InputContext, GamepadControl), GamepadBinding>();

        void Add(InputContext ctx, GamepadControl ctrl, InputCommand cmd, bool repeats = false, bool hold = false) =>
            map[(ctx, ctrl)] = new(cmd, repeats, hold);

        void AddNavigation(InputContext ctx)
        {
            Add(ctx, GamepadControl.DPadUp, new(InputAction.Navigate, Direction: InputDirection.Up), repeats: true);
            Add(ctx, GamepadControl.DPadDown, new(InputAction.Navigate, Direction: InputDirection.Down), repeats: true);
            Add(ctx, GamepadControl.DPadLeft, new(InputAction.Navigate, Direction: InputDirection.Left), repeats: true);
            Add(ctx, GamepadControl.DPadRight, new(InputAction.Navigate, Direction: InputDirection.Right), repeats: true);
            Add(ctx, GamepadControl.LeftStickUp, new(InputAction.Navigate, Direction: InputDirection.Up), repeats: true);
            Add(ctx, GamepadControl.LeftStickDown, new(InputAction.Navigate, Direction: InputDirection.Down), repeats: true);
            Add(ctx, GamepadControl.LeftStickLeft, new(InputAction.Navigate, Direction: InputDirection.Left), repeats: true);
            Add(ctx, GamepadControl.LeftStickRight, new(InputAction.Navigate, Direction: InputDirection.Right), repeats: true);
        }

        void AddSharedPlayer(InputContext ctx)
        {
            Add(ctx, GamepadControl.A, new(InputAction.Confirm));
            Add(ctx, GamepadControl.B, new(InputAction.Back));
            Add(ctx, GamepadControl.X, new(InputAction.TogglePlay));
            Add(ctx, GamepadControl.Y, new(InputAction.CycleSubtitleMode));
            Add(ctx, GamepadControl.LeftTrigger, new(InputAction.ReplayCue));
            Add(ctx, GamepadControl.RightTrigger, new(InputAction.TemporarySpeedUp), hold: true);
            Add(ctx, GamepadControl.Menu, new(InputAction.ToggleControls));
            Add(ctx, GamepadControl.View, new(InputAction.ToggleSidePanel));
        }

        // PlayerWatch
        AddSharedPlayer(InputContext.PlayerWatch);
        Add(InputContext.PlayerWatch, GamepadControl.DPadLeft, new(InputAction.PreviousCue));
        Add(InputContext.PlayerWatch, GamepadControl.DPadRight, new(InputAction.NextCue));
        Add(InputContext.PlayerWatch, GamepadControl.DPadUp, new(InputAction.RaiseVolume, 5), repeats: true);
        Add(InputContext.PlayerWatch, GamepadControl.DPadDown, new(InputAction.LowerVolume, 5), repeats: true);
        Add(InputContext.PlayerWatch, GamepadControl.LeftShoulder, new(InputAction.SeekBack, 10));
        Add(InputContext.PlayerWatch, GamepadControl.RightShoulder, new(InputAction.SeekForward, 10));
        Add(InputContext.PlayerWatch, GamepadControl.RightThumb, new(InputAction.PointFirstWord));

        // PlayerMenu
        AddSharedPlayer(InputContext.PlayerMenu);
        AddNavigation(InputContext.PlayerMenu);
        Add(InputContext.PlayerMenu, GamepadControl.LeftShoulder, new(InputAction.SeekBack, 10));
        Add(InputContext.PlayerMenu, GamepadControl.RightShoulder, new(InputAction.SeekForward, 10));

        // PlayerPanel
        AddSharedPlayer(InputContext.PlayerPanel);
        AddNavigation(InputContext.PlayerPanel);
        Add(InputContext.PlayerPanel, GamepadControl.LeftShoulder, new(InputAction.SwitchSection, -1));
        Add(InputContext.PlayerPanel, GamepadControl.RightShoulder, new(InputAction.SwitchSection, 1));

        // Browse
        Add(InputContext.Browse, GamepadControl.A, new(InputAction.Confirm));
        Add(InputContext.Browse, GamepadControl.B, new(InputAction.Back));
        Add(InputContext.Browse, GamepadControl.X, new(InputAction.More));
        Add(InputContext.Browse, GamepadControl.Y, new(InputAction.Search));
        AddNavigation(InputContext.Browse);
        Add(InputContext.Browse, GamepadControl.LeftShoulder, new(InputAction.SwitchSection, -1));
        Add(InputContext.Browse, GamepadControl.RightShoulder, new(InputAction.SwitchSection, 1));
        Add(InputContext.Browse, GamepadControl.Menu, new(InputAction.OpenSettings));

        return map.ToFrozenDictionary();
    }
}
