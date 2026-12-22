using System.Diagnostics;
using Android.Content;
using Android.Views;
using AndroidX.Media3.Common;
using AndroidX.Media3.DataSource;
using AndroidX.Media3.ExoPlayer;
using AndroidX.Media3.ExoPlayer.Source;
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
    private bool started;
    private bool streamFailed;
    private bool remote;
    private bool playbackBlocked = true;
    private bool disposed;

    // PlayerHost creates the engine on the main looper.
    public Media3PlaybackEngine(Context context, IUiDispatcher dispatcher, ITimerFactory timers, IAppLog log)
    {
        this.dispatcher = dispatcher;
        this.log = log;
        using var renderers = new DefaultRenderersFactory(context);
        renderers.SetExtensionRendererMode(DefaultRenderersFactory.ExtensionRendererModeOn);
        using var dataSource = new DefaultDataSource.Factory(context, httpFactory);
        using var mediaSource = new DefaultMediaSourceFactory(dataSource);
        using var builder = new ExoPlayerBuilder(context, renderers);
        builder.SetMediaSourceFactory(mediaSource);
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
    public (int Width, int Height, float PixelRatio) VideoSize { get; private set; } = (0, 0, 1);
    public string? ErrorMessage { get; private set; }
    public event Action<int, int, float>? VideoSizeChanged;
    public event Action<string>? Failed;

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
                positionTimer.Stop();
                stats.End();
                player.Stop();
            }

            tracks = [];
            loaded = started = streamFailed = choseAudio = false;
            ErrorMessage = null;
            remote = source is ServerVideoSource;
            VideoSize = (0, 0, 1);
            httpFactory.SetDefaultRequestProperties(source.HttpHeaders.ToDictionary(pair => pair.Key, pair => pair.Value));
            using var item = MediaItem.FromUri(source.PlaybackUri);
            opened = true;
            stats.Begin(startedAt);
            player.SetMediaItem(item, ToMilliseconds(startAt ?? TimeSpan.Zero));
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
    public void Seek(TimeSpan position) => Run(p => p.SeekTo(ToMilliseconds(position)));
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
    public void SetLoop(TimeSpan? start, TimeSpan? end) { }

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
        if (phase == Ready && !loaded)
        {
            loaded = true;
            stats.WriteOpen(player.VideoFormat ?? Media3Tracks.SelectedVideo(player.CurrentTracks));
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

        var duration = player.Duration;
        state.Publish(new PlaybackState(
            ReadPosition(), duration >= 0 ? TimeSpan.FromMilliseconds(duration) : null,
            !player.PlayWhenReady || player.PlayerError is not null,
            player.PlaybackParameters?.Speed ?? 1, player.Volume * 100, tracks,
            tracks.FirstOrDefault(track => track.Kind == MediaTrackKind.Audio && track.IsSelected)?.Id,
            loaded, started, phase == Ended, ReadVideo())
        {
            IsBuffering = phase == Buffering,
            StreamFailed = streamFailed
        });

        if (loaded && pendingOpen is { } completion)
        {
            pendingOpen = null;
            completion.TrySetResult();
        }
    }

    private TimeSpan ReadPosition() => TimeSpan.FromMilliseconds(Math.Max(0, player.CurrentPosition));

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
                    player.RemoveListener(listener);
                    player.RemoveAnalyticsListener(stats);
                    positionTimer.Dispose();
                    stats.End();
                    player.ClearVideoSurface();
                    player.Stop();
                    player.Release();
                    listener.Dispose();
                    stats.Dispose();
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

    private static long ToMilliseconds(TimeSpan value) => (long)Math.Max(0, value.TotalMilliseconds);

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
