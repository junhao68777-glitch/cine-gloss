using Android.App;
using Android.Content;
using Android.Media;
using Android.OS;
using Android.Views;
using CineGloss.Core.Input;
using CineGloss.Presentation.Player;
using CineGloss.Presentation.Player.Lookup;
using CineGloss.Presentation.Player.Touch;
using CineGloss.Presentation.Threading;
using ITimer = CineGloss.Presentation.Threading.ITimer;

namespace CineGloss.App.Android.Player;

internal sealed class GestureLayer : View
{
    private readonly Activity activity;
    private readonly PlayerViewModel model;
    private readonly AudioManager audio;
    private readonly ITimer timer;
    private readonly Action toggleControls;
    private readonly Action togglePlay;
    private readonly Action<TimeSpan?, TimeSpan> showSeek;
    private readonly Action<bool, double, bool> showLevel;
    private readonly Action<bool>? doubleTapSide;
    private readonly Func<bool>? swipeLevelsEnabled;
    private readonly Func<bool>? tryJump;
    private readonly Func<float, float, WordRef?>? wordAt;
    private readonly Action<WordRef, long>? onWordTap;
    private readonly Func<float, float, int?>? translationAt;
    private readonly Action<int>? onTranslationTap;
    private readonly PlayerGestureOptions options = new(0, 0);
    private readonly PlayerGestureClassifier classifier;
    private int pointer = -1;
    private long? lastUp;
    private float density = 1;
    private float brightnessAtDown;
    private int volumeAtDown;
    private int maxVolume;
    private TimeSpan? seekOrigin;
    private WordRef? downWord;
    private int? downTranslationCue;
    private float downWindowX;
    private float downWindowY;
    private long downTime;
    private bool wordOnly;
    private bool wordMovedTooFar;

    public GestureLayer(Activity activity, PlayerViewModel model, ITimerFactory timers, Action toggleControls,
        Action togglePlay, Action<TimeSpan?, TimeSpan> showSeek, Action<bool, double, bool> showLevel,
        Action<bool>? doubleTapSide = null, Func<bool>? swipeLevelsEnabled = null, Func<bool>? tryJump = null,
        Func<float, float, WordRef?>? wordAt = null, Action<WordRef, long>? onWordTap = null,
        Func<float, float, int?>? translationAt = null, Action<int>? onTranslationTap = null) : base(activity)
    {
        this.activity = activity;
        this.model = model;
        this.toggleControls = toggleControls;
        this.togglePlay = togglePlay;
        this.showSeek = showSeek;
        this.showLevel = showLevel;
        this.doubleTapSide = doubleTapSide;
        this.swipeLevelsEnabled = swipeLevelsEnabled;
        this.tryJump = tryJump;
        this.wordAt = wordAt;
        this.onWordTap = onWordTap;
        this.translationAt = translationAt;
        this.onTranslationTap = onTranslationTap;
        classifier = new PlayerGestureClassifier(options);
        audio = (AudioManager)activity.GetSystemService(Context.AudioService)!;
        timer = timers.Create(TimeSpan.FromMilliseconds(50), repeating: true);
        timer.Tick += (_, _) => Tick();
        ImportantForAccessibility = ImportantForAccessibility.No;
    }

    protected override void OnSizeChanged(int width, int height, int oldWidth, int oldHeight)
    {
        base.OnSizeChanged(width, height, oldWidth, oldHeight);
        Cancel();
        density = Resources?.DisplayMetrics?.Density ?? 1;
        classifier.Resize(width / density, height / density);
    }

    public override bool OnTouchEvent(MotionEvent? motion)
    {
        if (motion is null || !Enabled)
            return false;
        var time = motion.EventTime;
        if (motion.ActionMasked == MotionEventActions.Down)
        {
            var x = motion.GetX() / density;
            var y = motion.GetY() / density;
            var loc = new int[2];
            GetLocationInWindow(loc);
            var winX = loc[0] + motion.GetX();
            var winY = loc[1] + motion.GetY();
            var hitTranslationCue = translationAt?.Invoke(winX, winY);
            var hitWord = hitTranslationCue.HasValue ? null : wordAt?.Invoke(winX, winY);
            var hasDirectTarget = hitTranslationCue.HasValue || hitWord.HasValue;
            var inEdge = x < options.EdgeXDp || x > Width / density - options.EdgeXDp ||
                y < options.EdgeYDp || y > Height / density - options.EdgeYDp;

            if (inEdge && !hasDirectTarget)
                return false;

            pointer = motion.GetPointerId(0);
            downTranslationCue = hitTranslationCue;
            downWord = hitWord;
            downWindowX = winX;
            downWindowY = winY;
            downTime = time;
            wordMovedTooFar = false;
            wordOnly = inEdge;
            if (wordOnly)
                return true;

            seekOrigin = null;
            brightnessAtDown = ReadBrightness();
            volumeAtDown = audio.GetStreamVolume(global::Android.Media.Stream.Music);
            maxVolume = audio.GetStreamMaxVolume(global::Android.Media.Stream.Music);
            Apply(classifier.Down(x, y, time));
            if (!timer.IsRunning)
                timer.Start();
            return true;
        }

        if (pointer == -1)
            return false;
        var index = motion.FindPointerIndex(pointer);
        if (index < 0 || motion.ActionMasked is MotionEventActions.Cancel or MotionEventActions.PointerDown)
        {
            Cancel();
            return true;
        }

        var px = motion.GetX(index) / density;
        var py = motion.GetY(index) / density;
        var moveLoc = new int[2];
        GetLocationInWindow(moveLoc);
        var curWinX = moveLoc[0] + motion.GetX(index);
        var curWinY = moveLoc[1] + motion.GetY(index);
        var dxDp = (curWinX - downWindowX) / density;
        var dyDp = (curWinY - downWindowY) / density;
        if (dxDp * dxDp + dyDp * dyDp > options.DirectionLockDp * options.DirectionLockDp)
            wordMovedTooFar = true;

        switch (motion.ActionMasked)
        {
            case MotionEventActions.Move:
                if (!wordOnly)
                    Apply(classifier.Move(px, py, time));
                break;
            case MotionEventActions.Up:
                if (downTranslationCue is { } trCue && !wordMovedTooFar && time - downTime < options.HoldMs)
                {
                    Cancel();
                    onTranslationTap?.Invoke(trCue);
                }
                else if (downWord is { } word && !wordMovedTooFar && time - downTime < options.HoldMs)
                {
                    Cancel();
                    onWordTap?.Invoke(word, time);
                }
                else if (wordOnly)
                {
                    downTranslationCue = null;
                    downWord = null;
                    wordOnly = false;
                    pointer = -1;
                }
                else
                {
                    Apply(classifier.Up(px, py, time));
                    pointer = -1;
                    downTranslationCue = null;
                    downWord = null;
                    lastUp = time;
                }
                break;
        }
        return true;
    }

    private void Tick()
    {
        var now = SystemClock.UptimeMillis();
        Apply(classifier.Tick(now));
        if (pointer < 0 && (lastUp is null || now - lastUp.Value > options.DoubleTapMs))
            timer.Stop();
    }

    private void Apply(IReadOnlyList<PlayerGesture> gestures)
    {
        foreach (var gesture in gestures)
        {
            switch (gesture.Kind)
            {
                case PlayerGestureKind.SingleTap:
                    toggleControls();
                    break;
                case PlayerGestureKind.DoubleTapCenter:
                    togglePlay();
                    break;
                case PlayerGestureKind.DoubleTapLeft:
                    doubleTapSide?.Invoke(false);
                    break;
                case PlayerGestureKind.DoubleTapRight:
                    doubleTapSide?.Invoke(true);
                    break;
                case PlayerGestureKind.SeekDrag:
                    Seek(gesture);
                    break;
                case PlayerGestureKind.BrightnessDrag:
                    if (swipeLevelsEnabled?.Invoke() == false)
                        break;
                    var brightness = Math.Clamp(brightnessAtDown + gesture.LevelDelta, 0, 1);
                    SetBrightness((float)brightness);
                    showLevel(true, brightness, gesture.IsFinal);
                    break;
                case PlayerGestureKind.VolumeDrag:
                    if (swipeLevelsEnabled?.Invoke() == false)
                        break;
                    if (maxVolume > 0)
                    {
                        var volume = (int)Math.Round(Math.Clamp(volumeAtDown + gesture.LevelDelta * maxVolume, 0, maxVolume));
                        if (volume != audio.GetStreamVolume(global::Android.Media.Stream.Music))
                            audio.SetStreamVolume(global::Android.Media.Stream.Music, volume, 0);
                        showLevel(false, volume / (double)maxVolume, gesture.IsFinal);
                    }
                    break;
                case PlayerGestureKind.HoldStart:
                    model.Handle(new InputCommand(InputAction.TemporarySpeedUp));
                    break;
                case PlayerGestureKind.HoldEnd:
                    model.ReleaseHeldInput();
                    break;
            }
        }
    }

    private void Seek(PlayerGesture gesture)
    {
        if (model.Duration <= TimeSpan.Zero)
            return;
        if (tryJump is not null && !tryJump())
        {
            showSeek(null, TimeSpan.Zero);
            seekOrigin = null;
            return;
        }

        seekOrigin ??= model.Position;
        var target = TimeSpan.FromTicks(Math.Clamp((seekOrigin.Value + gesture.SeekOffset).Ticks, 0, model.Duration.Ticks));
        if (gesture.IsFinal)
        {
            model.SeekTo(target);
            showSeek(null, TimeSpan.Zero);
        }
        else
        {
            showSeek(target, target - seekOrigin.Value);
        }
    }

    private float ReadBrightness()
    {
        var overrideValue = activity.Window?.Attributes?.ScreenBrightness ?? -1;
        if (overrideValue >= 0)
            return overrideValue;

        return global::Android.Provider.Settings.System.GetInt(activity.ContentResolver,
            global::Android.Provider.Settings.System.ScreenBrightness, 128) / 255f;
    }

    private void SetBrightness(float brightness)
    {
        if (activity.Window is { Attributes: { } attributes } window)
        {
            attributes.ScreenBrightness = brightness;
            window.Attributes = attributes;
        }
    }

    public void Cancel()
    {
        Apply(classifier.Cancel());
        pointer = -1;
        downTranslationCue = null;
        downWord = null;
        wordOnly = false;
        wordMovedTooFar = false;
        lastUp = null;
        timer.Stop();
        showSeek(null, TimeSpan.Zero);
    }

    public void Release()
    {
        Cancel();
        SetBrightness(-1);
        timer.Dispose();
    }
}
