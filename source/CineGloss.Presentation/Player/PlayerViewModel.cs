using System.ComponentModel;
using System.Globalization;
using CineGloss.Core.Input;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Presentation.Playback;
using CineGloss.Presentation.Player.Lookup;
using CineGloss.Presentation.Player.Subtitles;
using CineGloss.Presentation.Text;
using CineGloss.Presentation.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using ITimer = CineGloss.Presentation.Threading.ITimer;

namespace CineGloss.Presentation.Player;

public sealed partial class PlayerViewModel : ObservableObject, IObserver<PlaybackState>, IAsyncDisposable
{
    public const string TemporarySpeedToast = "2× 播放中";

    private readonly PlayerSession session;
    private readonly IPlaybackEngine engine;
    private readonly IUiDispatcher dispatcher;
    private readonly ControlsAutoHide controls;
    private readonly ITimer toastTimer;
    private readonly IDisposable subscription;
    private readonly WatchProgressTracker? tracker;
    private readonly PlayerSubtitles? subtitles;
    private readonly PlayerLookup? lookup;
    private readonly GamepadCursor? cursor;
    private readonly ServerReconnectMonitor? reconnect;
    private TimeSpan reconnectPosition;
    private bool resumeAfterReconnect;
    private IReadOnlyList<MediaTrack>? lastTracks;
    private string? lastAudioId;
    private double? speedBeforeHold;
    private bool menuOpen;
    private bool missingDictionaryNotified;
    private bool lookupIncludesReferenceCue;
    private bool disposed;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(PositionText)), NotifyPropertyChangedFor(nameof(RemainingText))]
    public partial TimeSpan Position { get; private set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(DurationText)), NotifyPropertyChangedFor(nameof(RemainingText))]
    public partial TimeSpan Duration { get; private set; }
    [ObservableProperty] public partial bool IsPaused { get; private set; }
    [ObservableProperty] public partial double Volume { get; private set; }
    [ObservableProperty] public partial double Speed { get; private set; }
    private bool lastAudioPassthrough;
    [ObservableProperty] public partial string? AudioOutputText { get; private set; }
    [ObservableProperty] public partial IReadOnlyList<AudioTrackItem> AudioTracks { get; private set; }
    [ObservableProperty] public partial bool AreControlsVisible { get; private set; }
    [ObservableProperty] public partial bool IsSidePanelOpen { get; private set; }
    [ObservableProperty] public partial string? Toast { get; private set; }
    [ObservableProperty] public partial ServerNotice? Notice { get; set; }
    [ObservableProperty] public partial ReconnectPhase ConnectionPhase { get; private set; }

    public PlayerViewModel(PlayerSession session, IPlaybackEngine engine, IUiDispatcher dispatcher, ITimerFactory timers,
        WatchProgressTracker? tracker = null, PlayerSubtitles? subtitles = null, PlayerLookup? lookup = null,
        GamepadCursor? cursor = null, ServerReconnectMonitor? reconnect = null)
    {
        this.session = session;
        this.engine = engine;
        this.dispatcher = dispatcher;
        this.tracker = tracker;
        this.subtitles = subtitles;
        this.lookup = lookup;
        this.cursor = cursor;
        this.reconnect = reconnect;
        if (reconnect is not null)
        {
            reconnect.PhaseChanged += OnReconnectPhase;
            reconnect.ReopenRequested += OnReopenRequested;
        }
        AudioTracks = [];
        controls = new ControlsAutoHide(timers);
        AreControlsVisible = controls.IsVisible;
        controls.Changed += OnControlsChanged;
        toastTimer = timers.Create(TimeSpan.FromSeconds(2), repeating: false);
        toastTimer.Tick += OnToastTick;
        if (lookup is not null)
            lookup.PropertyChanged += OnLookupChanged;
        if (subtitles is not null)
            subtitles.PropertyChanged += OnSubtitlesChanged;
        subscription = engine.State.Subscribe(this);
    }

    public PlayerFocus Focus { get; } = new();
    public InputContext InputContext => Focus.Context;

    public string Title => session.Title;
    public PlayerSubtitles? Subtitles => subtitles;
    public PlayerLookup? Lookup => lookup;
    public bool LookupIncludesReferenceCue
    {
        get => lookupIncludesReferenceCue;
        set
        {
            if (lookupIncludesReferenceCue == value)
                return;
            lookupIncludesReferenceCue = value;
            UpdateLookupReferenceLine();
        }
    }
    public bool HasCues => subtitles?.HasCues == true;
    public string PositionText => TimeText.Format(Position);
    public string DurationText => TimeText.Format(Duration);
    public string RemainingText => "-" + TimeText.Format(Duration - Position);
    public IReadOnlyList<double> Speeds { get; } = Array.AsReadOnly(new[] { 0.75, 1, 1.25, 1.5 });

    public Task OpenAsync(CancellationToken ct) => engine.OpenAsync(session.Source, session.StartAt, ct).AsTask();
    public TimeSpan ReconnectPosition => reconnectPosition;
    public void RetryConnection() => reconnect?.Retry();

    public PlayerViewAction Handle(InputCommand command, bool isFullScreen = false)
    {
        if (InputActionTraits.ShowsControls(command.Action))
            ReportActivity();
        if (command.Phase == InputPhase.Released)
        {
            if (command.Action == InputAction.TemporarySpeedUp)
                ReleaseHeldInput();
            return PlayerViewAction.None;
        }
        switch (command.Action)
        {
            case InputAction.TogglePlay:
                if (ConnectionPhase != ReconnectPhase.Connected)
                    break;
                lookup?.NotifyManualPlayToggle();
                var willPause = !IsPaused;
                engine.SetPaused(willPause);
                if (willPause)
                    subtitles?.OnManualPause();
                break;
            case InputAction.PointFirstWord:
                cursor?.JumpToFirstWord();
                break;
            case InputAction.Confirm:
            case InputAction.ShowLineTranslation:
                if (subtitles?.ToggleLineTranslation() is { } lineToast) ShowToast(lineToast);
                break;
            case InputAction.TemporarySpeedUp:
                if (speedBeforeHold is null)
                {
                    speedBeforeHold = Speed > 0 ? Speed : 1.0;
                    engine.SetSpeed(2.0);
                    ShowPersistentToast(TemporarySpeedToast);
                }
                break;
            case InputAction.SeekBack: SeekTo(Position - TimeSpan.FromSeconds(command.Amount)); break;
            case InputAction.SeekForward: SeekTo(Position + TimeSpan.FromSeconds(command.Amount)); break;
            case InputAction.RaiseVolume: SetVolume(Volume + command.Amount); break;
            case InputAction.LowerVolume: SetVolume(Volume - command.Amount); break;
            case InputAction.CycleSubtitleMode:
                if (subtitles?.CycleMode() is { } modeToast) ShowToast(modeToast);
                break;
            case InputAction.PreviousCue:
                if (subtitles?.JumpPrevious() is { } prevToast) ShowToast(prevToast);
                break;
            case InputAction.NextCue:
                if (subtitles?.JumpNext() is { } nextToast) ShowToast(nextToast);
                break;
            case InputAction.ReplayCue:
                if (subtitles?.Replay() is { } replayToast) ShowToast(replayToast);
                break;
            case InputAction.ToggleCueLoop:
                if (subtitles?.ToggleLoop() is { } loopToast) ShowToast(loopToast);
                break;
            case InputAction.ToggleControls:
                Focus.ToggleControls(IsSidePanelOpen);
                UpdateControlsFocus();
                break;
            case InputAction.ToggleSidePanel:
                ToggleSidePanel();
                break;
            case InputAction.ToggleFullScreen: return PlayerViewAction.ToggleFullScreen;
            case InputAction.Back: return Back(isFullScreen);
        }
        return PlayerViewAction.None;
    }

    public bool PauseForOverlay()
    {
        if (IsPaused)
            return false;
        engine.SetPaused(true);
        return true;
    }

    public void ResumeAfterOverlay(bool pausedByOverlay)
    {
        if (pausedByOverlay)
            engine.SetPaused(false);
    }

    public PlayerViewAction Back(bool isFullScreen)
    {
        if (lookup?.CloseCard() == true)
            return PlayerViewAction.None;
        if (menuOpen)
            return PlayerViewAction.CloseMenu;
        if (Focus.LeaveControls(IsSidePanelOpen))
        {
            UpdateControlsFocus();
            return PlayerViewAction.None;
        }
        if (IsSidePanelOpen)
        {
            IsSidePanelOpen = false;
            return PlayerViewAction.None;
        }
        return isFullScreen ? PlayerViewAction.ExitFullScreen : PlayerViewAction.ExitPlayer;
    }

    public void ReleaseHeldInput()
    {
        if (speedBeforeHold is not { } previous)
            return;
        speedBeforeHold = null;
        engine.SetSpeed(previous);
        if (Toast == TemporarySpeedToast)
            Toast = null;
    }

    public void ToggleSidePanel() => IsSidePanelOpen = !IsSidePanelOpen;

    public void OpenSidePanel() => IsSidePanelOpen = true;

    partial void OnIsSidePanelOpenChanged(bool value)
    {
        if (value)
            Focus.PanelOpened();
        else
            Focus.PanelClosed();
        UpdateControlsFocus();
    }

    private void UpdateControlsFocus() => controls.SetControlsFocused(Focus.Area == PlayerFocusArea.Controls);

    public void ShowToastMessage(string message) => ShowToast(message);

    public void JumpToCue(int cueIndex)
    {
        if (subtitles?.JumpTo(cueIndex) is { } toast)
            ShowToast(toast);
    }
    public void SeekTo(TimeSpan position)
    {
        if (subtitles?.ClearLoop() is { } loopToast)
            ShowToast(loopToast);
        engine.Seek(TimeSpan.FromTicks(Math.Clamp(position.Ticks, 0, Duration.Ticks)));
    }

    public void SelectAudioTrack(string id)
    {
        if (AudioTracks.FirstOrDefault(track => track.Id == id) is not { } track)
            return;
        engine.SelectAudioTrack(id);
        ShowToast($"音轨：{track.Label}");
    }

    public void SelectSubtitleTrack(string id)
    {
        if (subtitles?.SelectTrack(id) is { } toast)
            ShowToast(toast);
    }

    public void SetSubtitleMode(SubtitleDisplayMode mode)
    {
        if (subtitles?.SetMode(mode) is { } toast)
            ShowToast(toast);
    }

    public void ToggleOriginalAssStyle()
    {
        if (subtitles?.ToggleOriginalAssStyle() is { } toast)
            ShowToast(toast);
    }

    public void ToggleTranslation(int cueIndex)
    {
        if (subtitles?.ToggleTranslation(cueIndex) is { } toast)
            ShowToast(toast);
    }

    public void SetSpeed(double speed)
    {
        engine.SetSpeed(speed);
        ShowToast($"倍速 {speed.ToString("0.0#", CultureInfo.InvariantCulture)}×");
    }

    public void SetVolume(double volume)
    {
        volume = Math.Clamp(volume, 0, 100);
        engine.SetVolume(volume);
        Volume = volume;
        ShowToast(FormattableString.Invariant($"音量 {volume:0}"));
    }

    public void ReportActivity() => controls.ReportActivity();
    public void SetPointerOverControls(bool over) => controls.SetPointerOverControls(over);
    public void SetGamepadCursorOverControls(bool over) => controls.SetGamepadCursorOverControls(over);
    public void SetMenuOpen(bool open)
    {
        menuOpen = open;
        controls.SetMenuOpen(open);
    }

    void IObserver<PlaybackState>.OnNext(PlaybackState state) => dispatcher.Post(() => ApplyState(state));
    void IObserver<PlaybackState>.OnError(Exception error) { }
    void IObserver<PlaybackState>.OnCompleted() { }

    private void ApplyState(PlaybackState state)
    {
        if (disposed)
            return;
        if (state.StreamFailed)
            reconnect?.Update(state);
        if (ConnectionPhase == ReconnectPhase.Connected && !state.StreamFailed)
        {
            tracker?.Update(state);
            Position = state.Position;
        }
        else if (state.IsPaused && state.IsLoaded && ConnectionPhase == ReconnectPhase.Reconnecting)
        {
            tracker?.Update(state with { Position = reconnectPosition, IsEnded = false });
        }
        Duration = state.Duration ?? TimeSpan.Zero;
        IsPaused = state.IsPaused;
        Speed = state.Speed;
        Volume = state.Volume;
        lookup?.OnPausedChanged(state.IsPaused);
        AudioOutputText = Text.AudioOutputText.Format(state.AudioOutput);
        var passthrough = state.AudioOutput?.IsPassthrough == true;
        if (!ReferenceEquals(lastTracks, state.Tracks) || lastAudioId != state.SelectedAudioTrackId || lastAudioPassthrough != passthrough)
        {
            lastTracks = state.Tracks;
            lastAudioId = state.SelectedAudioTrackId;
            lastAudioPassthrough = passthrough;
            AudioTracks = state.Tracks.Where(track => track.Kind == MediaTrackKind.Audio)
                .Select((track, index) =>
                {
                    var selected = track.Id == lastAudioId;
                    var name = AudioTrackLabel.Name(track, index + 1);
                    var detail = AudioTrackLabel.Detail(track);
                    var label = detail.Length == 0 ? name : $"{name} · {detail}";
                    if (selected && passthrough)
                    {
                        detail = detail.Length == 0 ? "直通" : $"{detail} · 直通";
                        label = $"{label} · 直通";
                    }
                    return new AudioTrackItem(track.Id, label, selected) { Name = name, Detail = detail };
                }).ToArray();
        }
        subtitles?.OnPlaybackState(state);
        if (!state.StreamFailed)
            reconnect?.Update(state);
    }

    private void OnReconnectPhase(object? sender, EventArgs args)
    {
        if (reconnect is null)
            return;
        if (reconnect.Phase == ReconnectPhase.Reconnecting && ConnectionPhase == ReconnectPhase.Connected)
        {
            reconnectPosition = Position;
            resumeAfterReconnect = !IsPaused;
            engine.SetPaused(true);
        }
        if (reconnect.Phase == ReconnectPhase.Connected)
            engine.SetPaused(!resumeAfterReconnect);
        ConnectionPhase = reconnect.Phase;
    }

    private async void OnReopenRequested(object? sender, EventArgs args)
    {
        if (reconnect is not { } monitor)
            return;
        var token = monitor.AttemptToken;
        var succeeded = false;
        try
        {
            await engine.OpenAsync(session.Source, reconnectPosition, token);
            succeeded = true;
        }
        catch (PlaybackOpenException) { }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally { monitor.ReopenCompleted(token, succeeded); }
    }

    private void ShowToast(string message)
    {
        toastTimer.Stop();
        Toast = message;
        toastTimer.Start();
    }

    private void ShowPersistentToast(string message)
    {
        toastTimer.Stop();
        Toast = message;
    }

    private void OnToastTick(object? sender, EventArgs args) => Toast = null;
    private void OnControlsChanged(object? sender, EventArgs args) => AreControlsVisible = controls.IsVisible;

    private void OnLookupChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayerLookup.Card) && lookup is not null)
            controls.SetCardOpen(lookup.Card is not null);
    }

    private void OnSubtitlesChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (subtitles is null)
            return;

        if (e.PropertyName is nameof(PlayerSubtitles.CurrentListIndex) or nameof(PlayerSubtitles.ListItems) or
            nameof(PlayerSubtitles.IsOriginalAssStyle) or nameof(PlayerSubtitles.IsDisplayOnly))
        {
            UpdateLookupReferenceLine();
            if (e.PropertyName != nameof(PlayerSubtitles.IsDisplayOnly))
                return;
        }
        else if (e.PropertyName != nameof(PlayerSubtitles.CurrentLines))
        {
            return;
        }

        var lines = subtitles.CurrentLines;
        lookup?.OnLinesChanged(subtitles.IsDisplayOnly ? [] : lines, subtitles.SelectedTrack?.Track.Id);
        if (!missingDictionaryNotified && lookup is { Availability: LexiconAvailability.Missing } &&
            lines.Any(static line => line.Words is { Count: > 0 }))
        {
            missingDictionaryNotified = true;
            ShowToast(string.IsNullOrEmpty(lookup.UnavailableText) ? "没有找到词典文件，查词不可用" : lookup.UnavailableText);
        }
    }

    private void UpdateLookupReferenceLine()
    {
        if (lookup is null || subtitles is null)
            return;

        SubtitleLine? line = null;
        if (lookupIncludesReferenceCue &&
            !subtitles.IsDisplayOnly &&
            !subtitles.IsOriginalAssStyle &&
            subtitles.CurrentListIndex is { } index &&
            index >= 0 && index < subtitles.ListItems.Count)
        {
            line = subtitles.ListItems[index].Line;
        }
        lookup.OnReferenceLineChanged(line, subtitles.SelectedTrack?.Track.Id);
    }

    public async ValueTask DisposeAsync()
    {
        if (!disposed)
        {
            disposed = true;
            subscription.Dispose();
            if (reconnect is not null)
            {
                reconnect.PhaseChanged -= OnReconnectPhase;
                reconnect.ReopenRequested -= OnReopenRequested;
                reconnect.Dispose();
            }
            controls.Changed -= OnControlsChanged;
            controls.Dispose();
            toastTimer.Tick -= OnToastTick;
            toastTimer.Dispose();
            if (lookup is not null)
            {
                lookup.PropertyChanged -= OnLookupChanged;
                lookup.Dispose();
            }
            if (subtitles is not null)
            {
                subtitles.PropertyChanged -= OnSubtitlesChanged;
                await subtitles.DisposeAsync();
            }
            tracker?.Stop();
        }
    }
}
