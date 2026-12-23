using System.Diagnostics;
using Android.Content;
using Android.Views;
using AndroidX.Media3.Common;
using AndroidX.Media3.DataSource;
using AndroidX.Media3.ExoPlayer;
using AndroidX.Media3.ExoPlayer.Analytics;
using AndroidX.Media3.ExoPlayer.Source;
using AndroidX.Media3.ExoPlayer.TrackSelection;
using AndroidX.Media3.ExoPlayer.Upstream;
using CineGloss.Core.Abstractions;
using CineGloss.Infrastructure.MediaServers;
using CineGloss.Core.Playback;
using CineGloss.Presentation.Threading;
using ITimer = CineGloss.Presentation.Threading.ITimer;

namespace CineGloss.App.Android.Playback;

internal sealed class Media3PlaybackEngine : IPlaybackEngine
{
    private const int Buffering = 2;
    private const int Ready = 3;
    private const int Ended = 4;
    private readonly IUiDispatcher dispatcher;
    private readonly IAppLog log;
    private readonly DefaultHttpDataSource.Factory httpFactory = new();
    private readonly DynamicBackBufferLoadControl loadControl;
    private readonly IExoPlayer player;
    private readonly Listener listener;
    private readonly PlaybackStats stats;
    private readonly ITimer positionTimer;
    private readonly StateFeed state;
    private IReadOnlyList<MediaTrack> tracks = [];
    private TaskCompletionSource? pendingOpen;
    private string? manualAudioTrack;
    private bool choseAudio;
    private bool opened;
    private bool loaded;
    private bool everLoaded;
    private bool seekable;
    private bool started;
    private bool streamFailed;
    private bool remote;
    private bool playbackBlocked = true;
    private bool disposed;
    private long currentFileSize;
    private TimeSpan timeOrigin;
    private TimeSpan? loopStart;
    private TimeSpan? loopEnd;
    private PlayerMessage? loopMessage;
    private LoopTarget? loopTarget;
    private long loopGeneration;

    // PlayerHost creates the engine on the main looper.
    public Media3PlaybackEngine(Context context, IUiDispatcher dispatcher, ITimerFactory timers, IAppLog log)
    {
        this.dispatcher = dispatcher;
        this.log = log;
        using var renderers = new DefaultRenderersFactory(context);
        renderers.SetExtensionRendererMode(DefaultRenderersFactory.ExtensionRendererModeOn);
        using var dataSource = new DefaultDataSource.Factory(context, httpFactory);
        using var mediaSource = new DefaultMediaSourceFactory(dataSource);
        using var loadControlBuilder = new DefaultLoadControl.Builder();
        loadControlBuilder.SetBufferDurationsMs(30_000, 50_000, 500, 2_000);
        loadControlBuilder.SetBackBuffer(DynamicBackBufferLoadControl.DefaultBackBufferMs, true);
        loadControl = new DynamicBackBufferLoadControl(loadControlBuilder.Build()
            ?? throw new InvalidOperationException("Could not create LoadControl."));
        using var builder = new ExoPlayerBuilder(context, renderers);
        builder.SetMediaSourceFactory(mediaSource);
        builder.SetLoadControl(loadControl);
        player = builder.Build() ?? throw new InvalidOperationException("Could not create ExoPlayer.");

        using var audioBuilder = new AudioAttributes.Builder();
        audioBuilder.SetUsage(C.UsageMedia);
        audioBuilder.SetContentType(C.AudioContentTypeMovie);
        using var audio = audioBuilder.Build();
        player.SetAudioAttributes(audio, false);
        player.SetHandleAudioBecomingNoisy(true);
        using var selection = player.TrackSelectionParameters?.BuildUpon();
        if (selection is not null)
        {
            selection.SetTrackTypeDisabled(C.TrackTypeText, true);
            player.TrackSelectionParameters = selection.Build();
        }

        state = new StateFeed(dispatcher);
        positionTimer = timers.Create(TimeSpan.FromMilliseconds(250), repeating: true);
        positionTimer.Tick += (_, _) => state.Publish(state.Current with { Position = ReadPosition() });
        stats = new PlaybackStats(log, timers);
        listener = new Listener(this);
        player.AddListener(listener);
        player.AddAnalyticsListener(stats);
    }

    public IObservable<PlaybackState> State => state;
    public PlaybackState CurrentState => state.Current;
    public bool CanSeek => loaded && seekable;
    public (int Width, int Height, float PixelRatio) VideoSize { get; private set; } = (0, 0, 1);
    public string? ErrorMessage { get; private set; }
    public event Action<int, int, float>? VideoSizeChanged;
    public event Action<string>? Failed;
    internal event Action? LoopSeeking;
#if CINEGLOSS_SELFTEST
    internal event Action<TimeSpan, TimeSpan>? LoopReached;
#endif

    public async ValueTask OpenAsync(IVideoSource source, TimeSpan? startAt, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var startedAt = Stopwatch.GetTimestamp();
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dispatcher.Post(() => BeginOpen(source, startAt, startedAt, ct, completion));
        using var cancellation = ct.Register(() => dispatcher.Post(() => CancelOpen(completion, ct)));
        await completion.Task.ConfigureAwait(false);
    }

    private void BeginOpen(IVideoSource source, TimeSpan? startAt, long startedAt, CancellationToken ct,
        TaskCompletionSource completion)
    {
        if (disposed)
        {
            completion.SetException(new ObjectDisposedException(nameof(Media3PlaybackEngine)));
            return;
        }
        if (ct.IsCancellationRequested)
        {
            completion.SetCanceled(ct);
            return;
        }

        pendingOpen?.TrySetCanceled();
        pendingOpen = completion;
        try
        {
            if (opened)
            {
                opened = false;
                CancelLoopMessage();
                positionTimer.Stop();
                stats.End();
                player.Stop();
            }

            tracks = [];
            loaded = seekable = started = streamFailed = choseAudio = false;
            ErrorMessage = null;
            remote = source is ServerVideoSource;
            currentFileSize = source.Identity.Size > 0 ? source.Identity.Size : 0;
            loadControl.SetBackBufferMs(DynamicBackBufferLoadControl.DefaultBackBufferMs);
            VideoSize = (0, 0, 1);
            httpFactory.SetDefaultRequestProperties(source.HttpHeaders.ToDictionary(pair => pair.Key, pair => pair.Value));
            using var item = MediaItem.FromUri(source.PlaybackUri);
            opened = true;
            stats.Begin(startedAt);
            player.SetMediaItem(item, ToMillisecondsCeil((startAt ?? TimeSpan.Zero) + timeOrigin));
            player.Prepare();
            player.PlayWhenReady = !playbackBlocked;
        }
        catch (Exception error)
        {
            opened = false;
            pendingOpen = null;
            stats.End();
            log.Write("playback.error", $"code={error.GetType().Name}");
            completion.TrySetException(new PlaybackOpenException("无法打开影片。"));
        }
    }

    private void CancelOpen(TaskCompletionSource completion, CancellationToken ct)
    {
        if (pendingOpen != completion)
            return;

        pendingOpen = null;
        opened = false;
        seekable = false;
        CancelLoopMessage();
        stats.End();
        positionTimer.Stop();
        player.Stop();
        completion.TrySetCanceled(ct);
    }

    public void SetPaused(bool paused) => Run(p => p.PlayWhenReady = !paused && !playbackBlocked);

    public void SetPlaybackBlocked(bool blocked) => Run(p =>
    {
        playbackBlocked = blocked;
        if (blocked)
            p.PlayWhenReady = false;
    });
    public void SetTimeOrigin(TimeSpan origin) => Run(p =>
    {
        var next = origin > TimeSpan.Zero ? origin : TimeSpan.Zero;
        if (timeOrigin == next)
            return;
        timeOrigin = next;
        if (loopStart is not null && loopEnd is not null && opened && loaded && seekable)
            ScheduleLoop(p);
        PublishState(isEnded: player.PlaybackState == Ended && !(loopStart is not null && seekable));
    });

    public void Seek(TimeSpan position) => Run(p =>
    {
        if (loaded && !seekable)
            return;
        p.SeekTo(ToMillisecondsCeil(position + timeOrigin));
    });
    public void SetSpeed(double speed) => Run(p => p.SetPlaybackSpeed((float)speed));
    public void SetVolume(double volume) => Run(p => p.Volume = (float)(Math.Clamp(volume, 0, 100) / 100));

    public void SelectAudioTrack(string id) => Run(p =>
    {
        if (Media3Tracks.SelectAudio(p, id))
            manualAudioTrack = id;
    });

    public void AttachSurface(Surface? surface) => Run(p =>
    {
        if (surface is null)
            p.ClearVideoSurface();
        else
            p.SetVideoSurface(surface);
    });

    public void SetEngineSubtitle(string? trackId, bool visible) { }
    public void AddSubtitleFile(string path) { }
    public void SetLoop(TimeSpan? start, TimeSpan? end) => Run(p =>
    {
        if (loaded && !seekable)
            return;
        if (start is not { } s || end is not { } e || e <= s)
        {
            loopGeneration++;
            loopStart = null;
            loopEnd = null;
            CancelLoopMessage();
            return;
        }
        loopStart = s > TimeSpan.Zero ? s : TimeSpan.Zero;
        loopEnd = e;
        if (opened && loaded)
            ScheduleLoop(p);
    });

    private void Run(Action<IExoPlayer> command) => dispatcher.Post(() =>
    {
        if (!disposed)
            command(player);
    });

    private void OnTracksChanged(Tracks? value)
    {
        if (!opened)
            return;

        tracks = Media3Tracks.Read(value);
        if (!choseAudio && DefaultAudioTrack.Choose(tracks) is { } defaultId)
        {
            choseAudio = true;
            Media3Tracks.SelectAudio(player, manualAudioTrack ?? defaultId);
        }
    }

    private void OnEvents()
    {
        if (!opened)
            return;

        var phase = player.PlaybackState;
        if (player.Duration > 0)
            loadControl.UpdateForMedia(currentFileSize, TimeSpan.FromMilliseconds(player.Duration));
        if (phase == Ready && !loaded)
        {
            loaded = true;
            everLoaded = true;
            seekable = player.IsCurrentMediaItemSeekable;
            stats.WriteOpen(player.VideoFormat ?? Media3Tracks.SelectedVideo(player.CurrentTracks));
            if (loopStart is not null && loopEnd is not null && seekable)
                ScheduleLoop(player);
        }
        else if (loaded)
        {
            seekable = player.IsCurrentMediaItemSeekable;
        }
        stats.ObserveBuffering(phase == Buffering, loaded);
        if (player.IsPlaying)
        {
            if (!positionTimer.IsRunning)
                positionTimer.Start();
        }
        else if (positionTimer.IsRunning)
        {
            positionTimer.Stop();
        }

        if (phase == Ended && loopStart is { } loopFrom && loopEnd is { } loopTo && seekable)
        {
            var actual = ReadPosition();
#if CINEGLOSS_SELFTEST
            LoopReached?.Invoke(loopTo, actual);
#endif
            LoopSeeking?.Invoke();
            player.SeekTo(ToMillisecondsCeil(loopFrom + timeOrigin));
            if (!playbackBlocked)
                player.PlayWhenReady = true;
            PublishState(isEnded: false);
            return;
        }

        PublishState(isEnded: phase == Ended);

        if (loaded && pendingOpen is { } completion)
        {
            pendingOpen = null;
            completion.TrySetResult();
        }
    }

    private void PublishState(bool isEnded)
    {
        var rawDuration = player.Duration;
        TimeSpan? duration = null;
        if (rawDuration >= 0)
        {
            var shifted = TimeSpan.FromMilliseconds(rawDuration) - timeOrigin;
            duration = shifted > TimeSpan.Zero ? shifted : TimeSpan.Zero;
        }
        state.Publish(new PlaybackState(
            ReadPosition(), duration,
            !player.PlayWhenReady || player.PlayerError is not null,
            player.PlaybackParameters?.Speed ?? 1, player.Volume * 100, tracks,
            tracks.FirstOrDefault(track => track.Kind == MediaTrackKind.Audio && track.IsSelected)?.Id,
            loaded, started, isEnded, ReadVideo())
        {
            IsBuffering = loaded && player.PlaybackState == Buffering,
            StreamFailed = everLoaded && streamFailed
        });
    }

    private TimeSpan ReadPosition()
    {
        var shifted = TimeSpan.FromMilliseconds(Math.Max(0, player.CurrentPosition)) - timeOrigin;
        return shifted > TimeSpan.Zero ? shifted : TimeSpan.Zero;
    }

    private void ScheduleLoop(IExoPlayer p)
    {
        CancelLoopMessage();
        var generation = ++loopGeneration;
        if (loopStart is null || loopEnd is not { } end || !opened)
            return;
        var endMs = ToMillisecondsCeil(end + timeOrigin);
        var durationMs = p.Duration;
        if (durationMs >= 0 && endMs >= durationMs - 50)
            return;

        var target = new LoopTarget(this, generation);
        if (p.CreateMessage(target) is not { } message)
        {
            target.Dispose();
            return;
        }
        message.SetLooper(global::Android.OS.Looper.MainLooper!);
        message.SetPosition(endMs);
        message.SetDeleteAfterDelivery(false);
        message.Send();
        loopTarget = target;
        loopMessage = message;
    }

    private void CancelLoopMessage()
    {
        if (loopMessage is { } msg)
        {
            loopMessage = null;
            msg.Cancel();
            msg.Dispose();
        }
        if (loopTarget is { } target)
        {
            loopTarget = null;
            target.Dispose();
        }
    }

    private void OnLoopMessage(long generation)
    {
        if (disposed || !opened || generation != loopGeneration || loopStart is not { } start || loopEnd is not { } end)
            return;
        if (loaded && !seekable)
            return;
        var actual = ReadPosition();
#if CINEGLOSS_SELFTEST
        LoopReached?.Invoke(end, actual);
#endif
        LoopSeeking?.Invoke();
        player.SeekTo(ToMillisecondsCeil(start + timeOrigin));
    }

    private VideoParams? ReadVideo()
    {
        var (width, height, _) = VideoSize;
        if (width <= 0 || height <= 0)
            return null;

        var color = player.VideoFormat?.ColorInfo;
        return new VideoParams(width, height, Media3Tracks.Primaries(color), Media3Tracks.Transfer(color));
    }

    private void OnVideoSize(VideoSize? size)
    {
        if (!opened || size is null)
            return;

        VideoSize = (size.Width, size.Height, size.PixelWidthHeightRatio);
        VideoSizeChanged?.Invoke(VideoSize.Width, VideoSize.Height, VideoSize.PixelRatio);
    }

    private void OnFirstFrame()
    {
        if (!opened || started)
            return;

        started = true;
        stats.WriteFirstFrame(player.VideoFormat ?? Media3Tracks.SelectedVideo(player.CurrentTracks));
    }

    private void OnPlayerError(PlaybackException? error)
    {
        if (!opened || error is null)
            return;

        var code = error.ErrorCodeName;
        log.Write("playback.error", $"code={code}");
        streamFailed = code?.StartsWith("ERROR_CODE_IO_", StringComparison.Ordinal) == true;
        var message = streamFailed ? "读取影片失败。" : "播放影片失败。";
        if (pendingOpen is { } completion)
        {
            pendingOpen = null;
            completion.TrySetException(new PlaybackOpenException(message));
        }
        else if (!streamFailed || !remote)
        {
            ErrorMessage = message;
            Failed?.Invoke(message);
        }
    }

    public ValueTask DisposeAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dispatcher.Post(() =>
        {
            try
            {
                if (!disposed)
                {
                    disposed = true;
                    pendingOpen?.TrySetCanceled();
                    pendingOpen = null;
                    CancelLoopMessage();
                    player.RemoveListener(listener);
                    player.RemoveAnalyticsListener(stats);
                    positionTimer.Dispose();
                    stats.End();
                    player.ClearVideoSurface();
                    player.Stop();
                    player.Release();
                    listener.Dispose();
                    stats.Dispose();
                    loadControl.Dispose();
                    httpFactory.Dispose();
                    state.Complete();
                }
                completion.SetResult();
            }
            catch (Exception error)
            {
                completion.SetException(error);
            }
        });
        return new ValueTask(completion.Task);
    }

    private static long ToMillisecondsCeil(TimeSpan value) => (long)Math.Max(0, Math.Ceiling(value.TotalMilliseconds));

    private sealed class DynamicBackBufferLoadControl(ILoadControl inner) : Java.Lang.Object, ILoadControl
    {
        public const int DefaultBackBufferMs = 10_000;
        private const int MaxBackBufferMs = 30_000;
        private const double MaxBackBufferBytes = 48.0 * 1024 * 1024;
        private long backBufferDurationUs = DefaultBackBufferMs * 1000L;

        public void SetBackBufferMs(int ms) =>
            Volatile.Write(ref backBufferDurationUs, Math.Clamp(ms, 0, MaxBackBufferMs) * 1000L);

        public void UpdateForMedia(long fileSizeBytes, TimeSpan duration) =>
            SetBackBufferMs(ComputeBackBufferMs(fileSizeBytes, duration));

        private static int ComputeBackBufferMs(long fileSizeBytes, TimeSpan duration)
        {
            if (fileSizeBytes <= 0 || duration <= TimeSpan.Zero)
                return DefaultBackBufferMs;
            var avgBytesPerSecond = fileSizeBytes / duration.TotalSeconds;
            if (avgBytesPerSecond <= 0)
                return DefaultBackBufferMs;
            var seconds = Math.Min(MaxBackBufferMs / 1000.0, MaxBackBufferBytes / avgBytesPerSecond);
            return (int)Math.Clamp(Math.Round(seconds * 1000.0), 0, MaxBackBufferMs);
        }

        public IAllocator GetAllocator(PlayerId? playerId) => inner.GetAllocator(playerId)!;
        public long GetBackBufferDurationUs(PlayerId? playerId) => Volatile.Read(ref backBufferDurationUs);
        public bool RetainBackBufferFromKeyframe(PlayerId? playerId) => true;
        public void OnPrepared(PlayerId? playerId) => inner.OnPrepared(playerId);
        public void OnStopped(PlayerId? playerId) => inner.OnStopped(playerId);
        public void OnReleased(PlayerId? playerId) => inner.OnReleased(playerId);
        public void OnTracksSelected(LoadControlParameters? parameters, TrackGroupArray? trackGroups, IExoTrackSelection[]? trackSelections) =>
            inner.OnTracksSelected(parameters, trackGroups, trackSelections);
        public bool ShouldContinueLoading(LoadControlParameters? parameters) => inner.ShouldContinueLoading(parameters);
        public bool ShouldContinuePreloading(PlayerId? playerId, Timeline? timeline, MediaSourceMediaPeriodId? mediaPeriodId, long bufferedDurationUs) =>
            inner.ShouldContinuePreloading(playerId, timeline, mediaPeriodId, bufferedDurationUs);
        public bool ShouldStartPlayback(LoadControlParameters? parameters) => inner.ShouldStartPlayback(parameters);

        protected override void Dispose(bool disposing)
        {
            if (disposing && inner is IDisposable disposable)
                disposable.Dispose();
            base.Dispose(disposing);
        }
    }

    private sealed class LoopTarget(Media3PlaybackEngine engine, long generation) : Java.Lang.Object, PlayerMessage.ITarget
    {
        public void HandleMessage(int messageType, Java.Lang.Object? message) => engine.OnLoopMessage(generation);
    }

    private sealed class Listener(Media3PlaybackEngine engine) : Java.Lang.Object, IPlayerListener
    {
        public void OnEvents(IPlayer? player, PlayerEvents? events) => engine.OnEvents();
        public void OnTracksChanged(Tracks? tracks) => engine.OnTracksChanged(tracks);
        public void OnVideoSizeChanged(VideoSize? size) => engine.OnVideoSize(size);
        public void OnRenderedFirstFrame() => engine.OnFirstFrame();
        public void OnPlayerError(PlaybackException? error) => engine.OnPlayerError(error);
    }

    private sealed class StateFeed(IUiDispatcher dispatcher) : IObservable<PlaybackState>
    {
        private readonly List<Subscription> subscriptions = [];
        private bool completed;
        public PlaybackState Current { get; private set; } = PlaybackState.Initial with { IsPaused = true };

        public IDisposable Subscribe(IObserver<PlaybackState> observer)
        {
            var entry = new Subscription(this, observer);
            dispatcher.Post(() =>
            {
                if (completed)
                    observer.OnCompleted();
                else
                {
                    subscriptions.Add(entry);
                    observer.OnNext(Current);
                }
            });
            return entry;
        }

        public void Publish(PlaybackState next)
        {
            if (completed || next == Current)
                return;
            Current = next;
            foreach (var entry in subscriptions.ToArray())
                if (subscriptions.Contains(entry))
                    entry.Observer.OnNext(next);
        }

        public void Complete()
        {
            completed = true;
            var remaining = subscriptions.ToArray();
            subscriptions.Clear();
            foreach (var entry in remaining)
                entry.Observer.OnCompleted();
        }

        private void Unsubscribe(Subscription entry) => dispatcher.Post(() => subscriptions.Remove(entry));

        private sealed class Subscription(StateFeed owner, IObserver<PlaybackState> observer) : IDisposable
        {
            public IObserver<PlaybackState> Observer { get; } = observer;
            public void Dispose() => owner.Unsubscribe(this);
        }
    }
}
