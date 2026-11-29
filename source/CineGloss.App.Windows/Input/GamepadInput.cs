using System.Diagnostics;
using CineGloss.Core.Input;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using WgiGamepad = Windows.Gaming.Input.Gamepad;

namespace CineGloss.App.Windows.Input;

internal sealed class GamepadInput : IDisposable
{
    private readonly Window window;
    private readonly DispatcherQueue queue;
    private readonly Func<IGamepadHandler?> currentHandler;
    private readonly bool emulation;
    private readonly GamepadInterpreter interpreter = new();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly DispatcherQueueTimer timer;
    private readonly GamepadEmulationServer? emulationServer;

    private WgiGamepad? currentGamepad;
    private IGamepadHandler? activeHandler;
    private TimeSpan lastTick;
    private bool windowActive;
    private bool disposed;

    public GamepadInput(Window window, DispatcherQueue queue, Func<IGamepadHandler?> currentHandler, bool emulation)
    {
        this.window = window;
        this.queue = queue;
        this.currentHandler = currentHandler;
        this.emulation = emulation;

        if (emulation)
            emulationServer = new GamepadEmulationServer();

        timer = queue.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(16);
        timer.IsRepeating = true;
        timer.Tick += OnTick;

        WgiGamepad.GamepadAdded += OnGamepadAdded;
        WgiGamepad.GamepadRemoved += OnGamepadRemoved;
        currentGamepad = WgiGamepad.Gamepads.FirstOrDefault();
        window.Activated += OnWindowActivated;
    }

    public bool LastInputWasGamepad { get; private set; }

    public void MarkOtherInput() => LastInputWasGamepad = false;

    public void ReleaseCurrent()
    {
        ReleaseActiveHandler();
        interpreter.Reset();
    }

    private void OnWindowActivated(object sender, WindowActivatedEventArgs args)
    {
        if (disposed)
            return;

        if (args.WindowActivationState == WindowActivationState.Deactivated)
        {
            windowActive = false;
            timer.Stop();
            ReleaseActiveHandler();
            interpreter.Reset();
        }
        else
        {
            windowActive = true;
            interpreter.Reset();
            lastTick = clock.Elapsed;
            UpdateTimerState();
        }
    }

    private void OnGamepadAdded(object? sender, WgiGamepad gamepad) =>
        queue.TryEnqueue(() =>
        {
            if (disposed)
                return;
            currentGamepad ??= gamepad;
            UpdateTimerState();
        });

    private void OnGamepadRemoved(object? sender, WgiGamepad gamepad) =>
        queue.TryEnqueue(() =>
        {
            if (disposed)
                return;
            if (ReferenceEquals(currentGamepad, gamepad))
            {
                ReleaseActiveHandler();
                interpreter.Reset();
                currentGamepad = WgiGamepad.Gamepads.FirstOrDefault();
                UpdateTimerState();
            }
        });

    private void UpdateTimerState()
    {
        var shouldRun = !disposed && windowActive && (currentGamepad is not null || emulation);
        if (shouldRun && !timer.IsRunning)
        {
            lastTick = clock.Elapsed;
            timer.Start();
        }
        else if (!shouldRun && timer.IsRunning)
        {
            timer.Stop();
        }
    }

    private void OnTick(DispatcherQueueTimer sender, object args)
    {
        if (disposed || !windowActive)
            return;

        var now = clock.Elapsed;
        var elapsed = now - lastTick;
        if (elapsed < TimeSpan.Zero)
            elapsed = TimeSpan.Zero;
        lastTick = now;

        var reading = ReadMerged();
        var handler = currentHandler();
        if (!ReferenceEquals(handler, activeHandler))
        {
            ReleaseActiveHandler();
            activeHandler = handler;
            interpreter.Reset();
        }

        var events = interpreter.Update(reading, now);
        if (handler is null)
            return;

        if (events.Count > 0)
            LastInputWasGamepad = true;

        foreach (var e in events)
        {
            if (!ReferenceEquals(handler, activeHandler))
                return;
            handler.OnGamepad(e);
        }

        if (ReferenceEquals(handler, activeHandler))
            handler.OnGamepadFrame(reading.RightX, reading.RightY, elapsed);
    }

    private GamepadReading ReadMerged()
    {
        var real = default(GamepadReading);
        if (currentGamepad is { } pad)
        {
            var r = pad.GetCurrentReading();
            real = new GamepadReading(
                (GamepadButtons)(uint)r.Buttons,
                r.LeftThumbstickX,
                r.LeftThumbstickY,
                r.RightThumbstickX,
                r.RightThumbstickY,
                r.LeftTrigger,
                r.RightTrigger);
        }

        if (emulationServer is null)
            return real;

        var emu = emulationServer.GetReading();
        return new GamepadReading(
            real.Buttons | emu.Buttons,
            PickLargerMagnitude(real.LeftX, emu.LeftX),
            PickLargerMagnitude(real.LeftY, emu.LeftY),
            PickLargerMagnitude(real.RightX, emu.RightX),
            PickLargerMagnitude(real.RightY, emu.RightY),
            PickLargerMagnitude(real.LeftTrigger, emu.LeftTrigger),
            PickLargerMagnitude(real.RightTrigger, emu.RightTrigger));
    }

    private static double PickLargerMagnitude(double a, double b) =>
        Math.Abs(a) >= Math.Abs(b) ? a : b;

    private void ReleaseActiveHandler()
    {
        if (activeHandler is { } handler)
        {
            activeHandler = null;
            handler.ReleaseGamepad();
        }
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        timer.Stop();
        timer.Tick -= OnTick;
        WgiGamepad.GamepadAdded -= OnGamepadAdded;
        WgiGamepad.GamepadRemoved -= OnGamepadRemoved;
        window.Activated -= OnWindowActivated;
        ReleaseActiveHandler();
        emulationServer?.Dispose();
    }
}
