using Android.App;
using Android.Content;
using Android.Media;
using Android.OS;
using Android.Views;
using CineGloss.App.Android.Playback;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;

namespace CineGloss.App.Android.Player;

internal sealed class PausePolicy : IDisposable
{
    private readonly Activity activity;
    private readonly Media3PlaybackEngine engine;
    private readonly IAppLog log;
    private readonly AudioManager audio;
    private readonly FocusListener listener;
    private readonly AudioFocusRequestClass request;
    private bool focused;
    private bool foreground;

    public PausePolicy(Activity activity, Media3PlaybackEngine engine, IAppLog log)
    {
        this.activity = activity;
        this.engine = engine;
        this.log = log;
        audio = (AudioManager)activity.GetSystemService(Context.AudioService)!;
        listener = new FocusListener(OnFocusChanged);
        using var attributesBuilder = new AudioAttributes.Builder();
        using var attributes = attributesBuilder.SetUsage(AudioUsageKind.Media)!
            .SetContentType(AudioContentType.Movie)!.Build();
        using var builder = new AudioFocusRequestClass.Builder(AudioFocus.Gain);
        using var handler = new Handler(Looper.MainLooper!);
        request = builder.SetAudioAttributes(attributes!)!.SetOnAudioFocusChangeListener(listener, handler)!.Build()!;
        activity.VolumeControlStream = global::Android.Media.Stream.Music;
    }

    public void Start() => foreground = true;

    public bool RequestPlayback()
    {
        if (!foreground)
            return false;
        if (!focused)
            focused = audio.RequestAudioFocus(request) == AudioFocusRequest.Granted;
        if (focused)
            engine.SetPlaybackBlocked(false);
        return focused;
    }

    public void Update(PlaybackState state)
    {
        if (foreground && state.IsLoaded && !state.IsPaused && !state.IsEnded)
            activity.Window?.AddFlags(WindowManagerFlags.KeepScreenOn);
        else
            activity.Window?.ClearFlags(WindowManagerFlags.KeepScreenOn);
    }

    public void Stop()
    {
        if (!foreground)
            return;
        foreground = false;
        Pause("background");
    }

    private void OnFocusChanged(AudioFocus change)
    {
        if (focused && change is AudioFocus.Loss or AudioFocus.LossTransient or AudioFocus.LossTransientCanDuck)
            Pause("audio_focus");
    }

    private void Pause(string reason)
    {
        engine.SetPlaybackBlocked(true);
        activity.Window?.ClearFlags(WindowManagerFlags.KeepScreenOn);
        if (focused)
        {
            focused = false;
            audio.AbandonAudioFocusRequest(request);
        }
        log.Write("playback.pause", $"reason={reason} position_ms={(long)engine.CurrentState.Position.TotalMilliseconds}");
    }

    public void Dispose()
    {
        Stop();
        request.Dispose();
        listener.Dispose();
    }

    private sealed class FocusListener(Action<AudioFocus> changed) : Java.Lang.Object, AudioManager.IOnAudioFocusChangeListener
    {
        public void OnAudioFocusChange(AudioFocus focusChange) => changed(focusChange);
    }
}
