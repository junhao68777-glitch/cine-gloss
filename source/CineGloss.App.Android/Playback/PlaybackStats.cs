using System.Diagnostics;
using AndroidX.Media3.Common;
using AndroidX.Media3.ExoPlayer;
using AndroidX.Media3.ExoPlayer.Analytics;
using CineGloss.Core.Abstractions;
using CineGloss.Presentation.Threading;
using ITimer = CineGloss.Presentation.Threading.ITimer;

namespace CineGloss.App.Android.Playback;

internal sealed class PlaybackStats : Java.Lang.Object, IAnalyticsListener
{
    private readonly IAppLog log;
    private readonly ITimer timer;
    private long? startedAt;
    private long? bufferingSince;
    private long rebufferMilliseconds;
    private int rebuffers;
    private int dropped;
    private int underruns;
    private long? bandwidthKbps;
    private string? videoDecoder;
    private string? audioDecoder;
    private int? audioChannels;
    private bool wroteOpen;

    public PlaybackStats(IAppLog log, ITimerFactory timers)
    {
        this.log = log;
        timer = timers.Create(TimeSpan.FromSeconds(30), repeating: true);
        timer.Tick += (_, _) => WriteStats();
    }

    public void Begin(long timestamp)
    {
        startedAt = timestamp;
        bufferingSince = bandwidthKbps = null;
        rebufferMilliseconds = rebuffers = dropped = underruns = 0;
        videoDecoder = audioDecoder = null;
        audioChannels = null;
        wroteOpen = false;
        timer.Start();
    }

    public void WriteOpen(Format? format)
    {
        if (wroteOpen || startedAt is null)
            return;

        wroteOpen = true;
        var codec = format?.SampleMimeType ?? "unknown";
        var width = Math.Max(0, format?.Width ?? 0);
        var height = Math.Max(0, format?.Height ?? 0);
        var range = Media3Tracks.Transfer(format?.ColorInfo) switch
        {
            "pq" => "pq",
            "hlg" => "hlg",
            null => "unknown",
            _ => "sdr"
        };
        log.Write("playback.open", FormattableString.Invariant(
            $"codec={codec} width={width} height={height} range={range}"));
    }

    public void WriteFirstFrame(Format? format)
    {
        if (startedAt is not { } timestamp)
            return;
        WriteOpen(format);
        log.Write("playback.first_frame", FormattableString.Invariant($"ms={ElapsedMs(timestamp)}"));
    }

    public void ObserveBuffering(bool buffering, bool loaded)
    {
        if (!loaded || startedAt is null)
            return;

        if (buffering && bufferingSince is null)
        {
            bufferingSince = Stopwatch.GetTimestamp();
            rebuffers++;
        }
        else if (!buffering && bufferingSince is { } since)
        {
            rebufferMilliseconds += ElapsedMs(since);
            bufferingSince = null;
        }
    }

    public void End()
    {
        if (startedAt is null)
            return;
        timer.Stop();
        WriteOpen(null);
        WriteStats();
        startedAt = null;
    }

    private void WriteStats()
    {
        var totalRebufferMs = rebufferMilliseconds + (bufferingSince is { } since ? ElapsedMs(since) : 0);
        log.Write("playback.stats", FormattableString.Invariant(
            $"rebuffers={rebuffers} rebuffer_ms={totalRebufferMs} dropped={dropped} underruns={underruns} bandwidth_kbps={bandwidthKbps} video_decoder={videoDecoder ?? "unknown"} audio_decoder={audioDecoder ?? "unknown"}"));
    }

    private void WriteDecoders() => log.Write("playback.decoders", FormattableString.Invariant(
        $"video_decoder={videoDecoder ?? "unknown"} audio_decoder={audioDecoder ?? "unknown"} channels={audioChannels}"));

    public void OnVideoDecoderInitialized(AnalyticsListenerEventTime? eventTime, string? name,
        long initializedTimestampMs, long initializationDurationMs)
    {
        if (startedAt is null)
            return;
        videoDecoder = name;
        WriteDecoders();
    }

    public void OnAudioDecoderInitialized(AnalyticsListenerEventTime? eventTime, string? name,
        long initializedTimestampMs, long initializationDurationMs)
    {
        if (startedAt is null)
            return;
        audioDecoder = name;
        WriteDecoders();
    }

    public void OnAudioInputFormatChanged(AnalyticsListenerEventTime? eventTime, Format? format,
        DecoderReuseEvaluation? decoderReuseEvaluation)
    {
        if (startedAt is null)
            return;
        audioChannels = format?.ChannelCount is > 0 ? format.ChannelCount : null;
        WriteDecoders();
    }

    public void OnDroppedVideoFrames(AnalyticsListenerEventTime? eventTime, int droppedFrames, long elapsedMs)
    {
        if (startedAt is not null)
            dropped += droppedFrames;
    }

    public void OnAudioUnderrun(AnalyticsListenerEventTime? eventTime, int bufferSize, long bufferSizeMs,
        long elapsedSinceLastFeedMs)
    {
        if (startedAt is not null)
            underruns++;
    }

    public void OnBandwidthEstimate(AnalyticsListenerEventTime? eventTime, int totalLoadTimeMs,
        long totalBytesLoaded, long bitrateEstimate)
    {
        if (startedAt is not null)
            bandwidthKbps = bitrateEstimate / 1000;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            timer.Dispose();
        base.Dispose(disposing);
    }

    private static long ElapsedMs(long timestamp) => (long)Stopwatch.GetElapsedTime(timestamp).TotalMilliseconds;
}
