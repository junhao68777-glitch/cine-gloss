using System.Globalization;
using System.IO.Pipes;
using System.Text;
using CineGloss.Core.Input;

namespace CineGloss.App.Windows.Input;

internal sealed class GamepadEmulationServer : IDisposable
{
    /// <summary>One pipe per process, so parallel test runs each drive their own window.</summary>
    public static string PipeName { get; } = $"CineGloss.GamepadEmulation.{Environment.ProcessId}";

    private readonly object gate = new();
    private readonly CancellationTokenSource cts = new();
    private readonly Task loopTask;
    private GamepadButtons buttons;
    private double leftX, leftY, rightX, rightY, leftTrigger, rightTrigger;

    public GamepadEmulationServer()
    {
        var token = cts.Token;
        loopTask = Task.Run(() => RunAsync(token));
    }

    public GamepadReading GetReading()
    {
        lock (gate)
            return new GamepadReading(buttons, leftX, leftY, rightX, rightY, leftTrigger, rightTrigger);
    }

    private async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var server = new NamedPipeServerStream(
                    PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                await server.WaitForConnectionAsync(ct).ConfigureAwait(false);
                using var reader = new StreamReader(server, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
                while (!ct.IsCancellationRequested)
                {
                    var line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
                    if (line is null)
                        break;
                    ApplyLine(line);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (IOException)
            {
                // Client disconnected or pipe error; accept next connection.
            }
        }
    }

    private void ApplyLine(string rawLine)
    {
        var parts = rawLine.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
            return;

        var verb = parts[0].ToLowerInvariant();
        if (verb is "down" or "up")
        {
            var pressed = verb == "down";
            if (!Enum.TryParse<GamepadControl>(parts[1], ignoreCase: true, out var control))
                return;
            lock (gate)
                ApplyControl(control, pressed);
            return;
        }

        if ((verb is "lstick" or "rstick") && parts.Length >= 3 &&
            double.TryParse(parts[1], CultureInfo.InvariantCulture, out var x) &&
            double.TryParse(parts[2], CultureInfo.InvariantCulture, out var y))
        {
            x = Math.Clamp(x, -1, 1);
            y = Math.Clamp(y, -1, 1);
            lock (gate)
            {
                if (verb == "lstick")
                {
                    leftX = x;
                    leftY = y;
                }
                else
                {
                    rightX = x;
                    rightY = y;
                }
            }
        }
    }

    private void ApplyControl(GamepadControl control, bool pressed)
    {
        switch (control)
        {
            case GamepadControl.LeftTrigger:
                leftTrigger = pressed ? 1.0 : 0.0;
                return;
            case GamepadControl.RightTrigger:
                rightTrigger = pressed ? 1.0 : 0.0;
                return;
        }

        var flag = control switch
        {
            GamepadControl.A => GamepadButtons.A,
            GamepadControl.B => GamepadButtons.B,
            GamepadControl.X => GamepadButtons.X,
            GamepadControl.Y => GamepadButtons.Y,
            GamepadControl.DPadUp => GamepadButtons.DPadUp,
            GamepadControl.DPadDown => GamepadButtons.DPadDown,
            GamepadControl.DPadLeft => GamepadButtons.DPadLeft,
            GamepadControl.DPadRight => GamepadButtons.DPadRight,
            GamepadControl.LeftShoulder => GamepadButtons.LeftShoulder,
            GamepadControl.RightShoulder => GamepadButtons.RightShoulder,
            GamepadControl.LeftThumb => GamepadButtons.LeftThumbstick,
            GamepadControl.RightThumb => GamepadButtons.RightThumbstick,
            GamepadControl.Menu => GamepadButtons.Menu,
            GamepadControl.View => GamepadButtons.View,
            _ => GamepadButtons.None
        };

        if (flag == GamepadButtons.None)
            return;

        if (pressed)
            buttons |= flag;
        else
            buttons &= ~flag;
    }

    public void Dispose()
    {
        cts.Cancel();
        cts.Dispose();
    }
}
