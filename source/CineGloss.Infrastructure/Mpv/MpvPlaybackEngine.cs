using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using CineGloss.Core.Playback;

namespace CineGloss.Infrastructure.Mpv;

public sealed class MpvPlaybackEngine : IPlaybackEngine, IMpvVideoOutput
{
    private static readonly (string Name, MpvFormat Format)[] ObservedProperties =
    [
        ("time-pos", MpvFormat.Double), ("duration", MpvFormat.Double),
        ("speed", MpvFormat.Double), ("volume", MpvFormat.Double),
        ("pause", MpvFormat.Flag), ("eof-reached", MpvFormat.Flag),
        ("track-list", MpvFormat.String), ("aid", MpvFormat.String), ("sid", MpvFormat.String),
        ("sub-start", MpvFormat.Double), ("video-params", MpvFormat.String),
        ("audio-codec-name", MpvFormat.String), ("audio-out-params", MpvFormat.String),
        ("paused-for-cache", MpvFormat.Flag), ("seeking", MpvFormat.Flag),
    ];

    private string? audioCodecName;
    private volatile bool audioInitializationFailed;
    private volatile bool playbackStarted;
    private readonly object gate = new();
    private readonly StateObservable state = new();
    private readonly MpvRemotePosition remotePosition = new();
    private readonly Action<string, string>? mpvLog;
    private readonly nint handle;
    private readonly Thread eventThread;
    private volatile bool stopping;
    private bool eventLoopEnded;
    private Task? disposal;
    private PendingOpen? pending;
    private Exception? eventFailure;
    private long? loadedEntry;
    private volatile bool logRemotePlayback;

    public MpvPlaybackEngine(IEnumerable<KeyValuePair<string, string>> options, Action<string, string>? mpvLog = null, string mpvLogLevel = "warn")
    {
        this.mpvLog = mpvLog;
        handle = MpvNative.Create();
        if (handle == 0)
            throw new InvalidOperationException("mpv_create returned a null handle.");

        try
        {
            var monitorAudioInitialization = false;
            SetInitialOption("keep-open", "yes");
            foreach (var option in new[] { "input-default-bindings", "input-vo-keyboard", "osc", "sub-visibility", "secondary-sub-visibility" })
                SetInitialOption(option, "no");

            foreach (var (name, value) in options)
            {
                SetInitialOption(name, value);
                if (name == "audio-spdif")
                    monitorAudioInitialization = value.Length > 0;
            }

            MpvException.Check(MpvNative.Initialize(handle));
            if (mpvLog is not null || monitorAudioInitialization)
                MpvException.Check(MpvNative.RequestLogMessages(handle, mpvLog is not null ? mpvLogLevel : "warn"));

            for (var i = 0; i < ObservedProperties.Length; i++)
            {
                var (name, format) = ObservedProperties[i];
                MpvException.Check(MpvNative.ObserveProperty(handle, (ulong)i, name, format));
            }

            eventThread = new Thread(RunEvents) { IsBackground = true, Name = "mpv-events" };
            eventThread.Start();
        }
        catch
        {
            _ = Task.Run(() => MpvNative.TerminateDestroy(handle));
            throw;
        }
    }

    public IObservable<PlaybackState> State => state;
    public event EventHandler? VideoReconfigured;

    public async ValueTask OpenAsync(IVideoSource source, TimeSpan? startAt, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(source);
        ct.ThrowIfCancellationRequested();
        var uri = source.PlaybackUri;
        var operation = new PendingOpen();
        lock (gate)
        {
            ThrowIfStopped();
            if (pending is not null)
                throw new InvalidOperationException("A file is already opening.");

            ct.ThrowIfCancellationRequested();
            var headers = source.HttpHeaders;
            logRemotePlayback = headers.Count > 0;
            MpvException.Check(MpvNative.Command(handle, ["change-list", "http-header-fields", "clr", "", null]));
            foreach (var (name, value) in headers)
                MpvException.Check(MpvNative.Command(handle, ["change-list", "http-header-fields", "append", $"{name}: {value}", null]));
            string?[] arguments = startAt is { } start
                ? ["loadfile", uri, "replace", "-1", $"start={FormatNumber(start.TotalSeconds)}", null]
                : ["loadfile", uri, "replace", null];
            var result = MpvNative.Command(handle, arguments);
            if (result < 0)
                throw new PlaybackOpenException(MpvException.GetMessage(result));
            pending = operation;
        }

        await operation.Completion.Task.WaitAsync(ct).ConfigureAwait(false);
    }

    // libmpv can stall before PLAYBACK_RESTART after WASAPI rejects bitstream initialization.
    public async Task RetryStalledAudioWithPcmAsync(IVideoSource source, TimeSpan? startAt, CancellationToken ct)
    {
        await Task.Delay(TimeSpan.FromSeconds(3), ct);
        if (playbackStarted || !audioInitializationFailed || GetPropertyString("audio-out-params") is not null)
            return;

        SetProperty("audio-spdif", "");
        await OpenAsync(source, startAt, ct);
    }

    public void SetPaused(bool paused) => SetProperty("pause", paused ? "yes" : "no");
    public void SetSpeed(double speed) => SetProperty("speed", FormatNumber(speed));
    public void SetVolume(double volume) => SetProperty("volume", FormatNumber(Math.Clamp(volume, 0, 100)));
    public void SelectAudioTrack(string id) => SetProperty("aid", id);

    public void SetEngineSubtitle(string? trackId, bool visible)
    {
        lock (gate)
        {
            ThrowIfStopped();
            MpvException.Check(MpvNative.SetPropertyString(handle, "sub-visibility", visible ? "yes" : "no"));
            MpvException.Check(MpvNative.SetPropertyString(handle, "sid", trackId ?? "no"));
        }
    }

    public void AddSubtitleFile(string path)
    {
        lock (gate)
        {
            ThrowIfStopped();
            MpvException.Check(MpvNative.Command(handle, ["sub-add", path, "auto", null]));
        }
    }

    public void SetLoop(TimeSpan? start, TimeSpan? end)
    {
        lock (gate)
        {
            ThrowIfStopped();
            MpvException.Check(MpvNative.SetPropertyString(handle, "ab-loop-a", start is { } s ? FormatNumber(s.TotalSeconds) : "no"));
            MpvException.Check(MpvNative.SetPropertyString(handle, "ab-loop-b", end is { } e ? FormatNumber(e.TotalSeconds) : "no"));
        }
    }

    public void Seek(TimeSpan position)
    {
        lock (gate)
        {
            ThrowIfStopped();
            MpvException.Check(MpvNative.Command(handle, ["seek", FormatNumber(position.TotalSeconds), "absolute+exact", null]));
            if (logRemotePlayback)
                remotePosition.BeginSeek();
        }
    }

    public long GetSwapChainHandle() => long.TryParse(GetPropertyString("display-swapchain"),
        NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;

    public void SetCompositionSize(int width, int height) =>
        SetProperty("d3d11-composition-size", FormattableString.Invariant($"{width}x{height}"));

    public void ApplyDisplay(DisplayHdrState state, DisplayKind kind)
    {
        foreach (var (name, value) in MpvVideoOptions.ForDisplay(state, kind))
            SetProperty(name, value);
    }

    public void SetSubtitlePosition(double subPos) => SetProperty("sub-pos", FormatNumber(Math.Clamp(subPos, 0, 150)));

    public string? GetPropertyString(string name)
    {
        lock (gate)
        {
            ThrowIfStopped();
            return ReadPropertyString(name);
        }
    }

    private string? ReadPropertyString(string name)
    {
        var data = MpvNative.GetPropertyString(handle, name);
        if (data == 0)
            return null;

        try { return Marshal.PtrToStringUTF8(data); }
        finally { MpvNative.Free(data); }
    }

    public ValueTask DisposeAsync()
    {
        lock (gate)
        {
            if (disposal is null)
            {
                stopping = true;
                MpvNative.Wakeup(handle);
                disposal = Task.Run(FinishDisposal);
            }

            return new ValueTask(disposal);
        }
    }

    private void FinishDisposal()
    {
        // Do not free storage that mpv_wait_event or an event callback can still access.
        if (!eventThread.Join(TimeSpan.FromSeconds(5)))
        {
            _ = Task.Run(() =>
            {
                eventThread.Join();
                DestroyHandle();
            });
            throw new TimeoutException("The mpv event thread did not stop within five seconds.");
        }

        DestroyHandle();
    }

    private void DestroyHandle()
    {
        MpvNative.TerminateDestroy(handle);
        state.Complete(eventFailure);
    }

    private void SetInitialOption(string name, string value) => MpvException.Check(MpvNative.SetOptionString(handle, name, value));

    private void SetProperty(string name, string value)
    {
        lock (gate)
        {
            ThrowIfStopped();
            MpvException.Check(MpvNative.SetPropertyString(handle, name, value));
        }
    }

    private void ThrowIfStopped()
    {
        ObjectDisposedException.ThrowIf(stopping, this);
        if (eventLoopEnded)
            throw new InvalidOperationException("The mpv event thread has stopped.", eventFailure);
    }

    private static string FormatNumber(double value) => value.ToString(CultureInfo.InvariantCulture);

    private unsafe void RunEvents()
    {
        try
        {
            while (!stopping)
            {
                var evt = *MpvNative.WaitEvent(handle, -1);
                if (stopping || evt.Id == MpvEventId.Shutdown)
                    break;

                HandleEvent(evt);
            }
        }
        catch (Exception exception)
        {
            eventFailure = exception;
        }
        finally
        {
            lock (gate)
            {
                eventLoopEnded = true;
                pending?.Completion.TrySetException(eventFailure ?? new PlaybackOpenException("mpv stopped while opening the file."));
                pending = null;
            }

            if (!stopping)
                state.Complete(eventFailure);
        }
    }

    private unsafe void HandleEvent(MpvEvent evt)
    {
        switch (evt.Id)
        {
            case MpvEventId.StartFile:
                loadedEntry = *(long*)evt.Data;
                playbackStarted = false;
                audioInitializationFailed = false;
                audioCodecName = null;
                lock (gate)
                {
                    remotePosition.Reset();
                    if (pending is not null)
                        pending.PlaylistEntryId = *(long*)evt.Data;
                }
                state.Update(previous => PlaybackState.Initial with
                {
                    IsPaused = previous.IsPaused,
                    Speed = previous.Speed,
                    Volume = previous.Volume,
                });
                break;
            case MpvEventId.FileLoaded:
                state.Update(previous => previous with { IsLoaded = true });
                FinishOpen();
                break;
            case MpvEventId.PlaybackRestart:
                lock (gate)
                    remotePosition.PlaybackRestarted();
                playbackStarted = true;
                state.Update(previous => previous.IsLoaded ? previous with { HasStarted = true } : previous);
                break;
            case MpvEventId.EndFile:
                var end = *(MpvEventEndFile*)evt.Data;
                if (end.Error < 0)
                {
                    if (!FinishOpen(new PlaybackOpenException(MpvException.GetMessage(end.Error)), end.PlaylistEntryId)
                        && loadedEntry == end.PlaylistEntryId)
                        state.Update(previous => previous.IsLoaded ? previous with { StreamFailed = true } : previous);
                }
                break;
            case MpvEventId.VideoReconfig:
                VideoReconfigured?.Invoke(this, EventArgs.Empty);
                break;
            case MpvEventId.PropertyChange:
                UpdateProperty(*(MpvEventProperty*)evt.Data);
                break;
            case MpvEventId.LogMessage:
                var message = *(MpvEventLogMessage*)evt.Data;
                var prefix = Marshal.PtrToStringUTF8(message.Prefix) ?? "";
                var text = Marshal.PtrToStringUTF8(message.Text) ?? "";
                if (prefix == "ao" && text.StartsWith("Failed to initialize audio driver 'wasapi'", StringComparison.Ordinal))
                    audioInitializationFailed = true;
                if (!logRemotePlayback)
                    mpvLog?.Invoke(prefix, text);
                break;
        }
    }

    private bool FinishOpen(PlaybackOpenException? error = null, long? failedEntryId = null)
    {
        lock (gate)
        {
            if (pending?.PlaylistEntryId is not { } entryId || (failedEntryId is { } failedId && failedId != entryId))
                return false;

            if (error is null)
                pending.Completion.TrySetResult();
            else
                pending.Completion.TrySetException(error);
            pending = null;
            return true;
        }
    }

    private static unsafe double? ReadDouble(MpvEventProperty property) =>
        property.Format == MpvFormat.Double ? *(double*)property.Data : null;

    private static unsafe bool ReadFlag(MpvEventProperty property) =>
        property.Format == MpvFormat.Flag && *(int*)property.Data != 0;

    private static unsafe string? ReadString(MpvEventProperty property) =>
        property.Format == MpvFormat.String ? Marshal.PtrToStringUTF8(*(nint*)property.Data) : null;

    private EngineSubtitle? ReadEngineSubtitle(MpvEventProperty property)
    {
        if (ReadDouble(property) is not { } startSeconds)
            return null;
        var data = MpvNative.GetPropertyString(handle, "sub-text");
        if (data == 0)
            return null;
        string? text;
        try { text = Marshal.PtrToStringUTF8(data); }
        finally { MpvNative.Free(data); }
        return string.IsNullOrEmpty(text) ? null : new EngineSubtitle(TimeSpan.FromSeconds(startSeconds), text);
    }

    private void UpdateProperty(MpvEventProperty property)
    {
        var name = Marshal.PtrToStringUTF8(property.Name);
        if (name == "audio-codec-name")
            audioCodecName = ReadString(property);
        if (logRemotePlayback && HandleRemotePositionProperty(name, property))
            return;

        state.Update(previous => name switch
        {
            "time-pos" => previous with { Position = TimeSpan.FromSeconds(ReadDouble(property) ?? 0) },
            "duration" => previous with { Duration = ReadDouble(property) is { } seconds ? TimeSpan.FromSeconds(seconds) : null },
            "speed" => previous with { Speed = ReadDouble(property) ?? 1 },
            "volume" => previous with { Volume = ReadDouble(property) ?? 100 },
            "pause" => previous with { IsPaused = ReadFlag(property) },
            "paused-for-cache" => previous with { IsBuffering = ReadFlag(property) },
            "eof-reached" => previous with { IsEnded = ReadFlag(property) },
            "track-list" => previous with { Tracks = ParseTracks(ReadString(property)) },
            "aid" => previous with { SelectedAudioTrackId = ReadString(property) is { } id && id != "no" ? id : null },
            "sid" => previous with { SelectedSubtitleTrackId = ReadString(property) is { } id && id != "no" ? id : null },
            "sub-start" => previous with { EngineSubtitle = ReadEngineSubtitle(property) },
            "video-params" => previous with { Video = ParseVideo(ReadString(property)) },
            "audio-codec-name" when previous.AudioOutput is { } output => previous with { AudioOutput = output with { CodecName = audioCodecName } },
            "audio-out-params" => previous with { AudioOutput = ParseAudio(ReadString(property), audioCodecName) },
            _ => previous,
        });
    }

    private bool HandleRemotePositionProperty(string? name, MpvEventProperty property)
    {
        switch (name)
        {
            case "time-pos":
                lock (gate)
                {
                    if (ReadDouble(property) is not { } seconds)
                        return true;

                    if (remotePosition.IsSeeking)
                        ConfirmRemoteSeek();
                    else
                        state.Update(previous => remotePosition.Update(previous, TimeSpan.FromSeconds(seconds)));
                }
                return true;
            case "seeking" when property.Format == MpvFormat.Flag && !ReadFlag(property):
                lock (gate)
                {
                    if (remotePosition.IsSeeking)
                        ConfirmRemoteSeek();
                }
                return true;
            case "pause" when ReadFlag(property):
                // keep-open can send its automatic pause before the EOF property change.
                if (ReadPropertyString("eof-reached") == "yes")
                    UpdateRemoteEnd();
                return false;
            case "eof-reached" when ReadFlag(property):
                UpdateRemoteEnd();
                return true;
            default:
                return false;
        }
    }

    private void ConfirmRemoteSeek()
    {
        if (!remotePosition.HasRestarted || ReadSeconds("time-pos") is not { } position)
            return;

        var cacheEnd = ReadSeconds("demuxer-cache-time");
        if (ReadPropertyString("seeking") == "no" && ReadPropertyString("eof-reached") == "no")
            state.Update(previous => remotePosition.Update(previous, position, cacheEnd));
    }

    private void UpdateRemoteEnd()
    {
        lock (gate)
        {
            var cacheEnd = ReadSeconds("demuxer-cache-time");
            state.Update(previous => remotePosition.End(previous, cacheEnd));
        }
    }

    private TimeSpan? ReadSeconds(string name) =>
        double.TryParse(ReadPropertyString(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
            ? TimeSpan.FromSeconds(seconds) : null;

    private static IReadOnlyList<MediaTrack> ParseTracks(string? json)
    {
        try { return MpvTrackListParser.Parse(json); }
        catch (JsonException) { return []; }
    }

    private static AudioOutputInfo? ParseAudio(string? json, string? codecName)
    {
        if (string.IsNullOrEmpty(json))
            return null;

        try
        {
            using var document = JsonDocument.Parse(json);
            var value = document.RootElement;
            if (MpvTrackListParser.ReadString(value, "format") is not { } format ||
                MpvTrackListParser.ReadInt(value, "channel-count") is not { } channelCount)
                return null;

            return new(codecName, format, channelCount, MpvTrackListParser.ReadString(value, "hr-channels"));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static VideoParams? ParseVideo(string? json)
    {
        if (string.IsNullOrEmpty(json))
            return null;

        try
        {
            using var document = JsonDocument.Parse(json);
            var value = document.RootElement;
            if (MpvTrackListParser.ReadInt(value, "w") is not { } width || MpvTrackListParser.ReadInt(value, "h") is not { } height)
                return null;

            return new(width, height, MpvTrackListParser.ReadString(value, "primaries"), MpvTrackListParser.ReadString(value, "gamma"));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed class PendingOpen
    {
        public long? PlaylistEntryId { get; set; }
        public TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
