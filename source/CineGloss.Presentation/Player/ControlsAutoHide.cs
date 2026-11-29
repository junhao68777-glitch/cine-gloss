using CineGloss.Presentation.Threading;
using ITimer = CineGloss.Presentation.Threading.ITimer;

namespace CineGloss.Presentation.Player;

public sealed class ControlsAutoHide : IDisposable
{
    private readonly ITimer timer;
    private bool paused;
    private bool menuOpen;
    private bool pointerOverControls;
    private bool gamepadCursorOverControls;
    private bool cardOpen;
    private bool controlsFocused;

    public ControlsAutoHide(ITimerFactory timers)
    {
        timer = timers.Create(TimeSpan.FromSeconds(3), repeating: false);
        timer.Tick += OnTick;
        timer.Start();
    }

    public bool IsVisible { get; private set; } = true;
    public event EventHandler? Changed;
    private bool IsInhibited => paused || menuOpen || pointerOverControls || gamepadCursorOverControls || cardOpen || controlsFocused;

    public void ReportActivity()
    {
        SetVisible(true);
        timer.Stop();
        if (!IsInhibited)
            timer.Start();
    }

    public void SetPaused(bool value) => SetInhibitor(ref paused, value);
    public void SetMenuOpen(bool value) => SetInhibitor(ref menuOpen, value);
    public void SetPointerOverControls(bool value) => SetInhibitor(ref pointerOverControls, value);
    public void SetGamepadCursorOverControls(bool value) => SetInhibitor(ref gamepadCursorOverControls, value);
    public void SetCardOpen(bool value) => SetInhibitor(ref cardOpen, value);

    public void SetControlsFocused(bool value) => SetInhibitor(ref controlsFocused, value);

    private void SetInhibitor(ref bool flag, bool value)
    {
        if (flag == value)
            return;
        flag = value;
        ReportActivity();
    }

    private void OnTick(object? sender, EventArgs args)
    {
        if (!IsInhibited)
            SetVisible(false);
    }

    private void SetVisible(bool value)
    {
        if (value == IsVisible)
            return;
        IsVisible = value;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        timer.Tick -= OnTick;
        timer.Dispose();
    }
}
